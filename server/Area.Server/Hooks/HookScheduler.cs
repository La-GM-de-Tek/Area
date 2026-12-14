using Area.Core.Connectors;
using Area.Core.Engine;
using Area.Server.Engine;
using Area.Server.Features.Connections;
using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Area.Server.Hooks;

public sealed partial class HookScheduler(
    IServiceScopeFactory scopes,
    ConnectorRegistry registry,
    TimeProvider time,
    IOptions<EngineOptions> options,
    ILogger<HookScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval, time);
        do
        {
            await PollAllAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task PollAllAsync(CancellationToken ct)
    {
        List<Guid> ids;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AreaDbContext>();
            ids = await db.Workflows.Where(w => w.Enabled).Select(w => w.Id).ToListAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogListFailed(logger, ex);
            return;
        }

        var parallel = new ParallelOptions { MaxDegreeOfParallelism = options.Value.PollParallelism, CancellationToken = ct };
        await Parallel.ForEachAsync(ids, parallel, PollOneAsync);
    }

    private async ValueTask PollOneAsync(Guid workflowId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AreaDbContext>();
        try
        {
            var workflow = await db.Workflows.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workflowId && w.Enabled, ct);
            if (workflow is null)
            {
                return;
            }

            var trigger = registry.FindTrigger(workflow.TriggerType) ?? throw new InvalidOperationException($"Unknown trigger '{workflow.TriggerType}'.");
            var connector = registry.ConnectorOf(workflow.TriggerType)!;
            var token = connector.Auth == AuthKind.OAuth2
                ? await scope.ServiceProvider.GetRequiredService<ConnectionTokens>().GetAccessTokenAsync(workflow.UserId, connector.Id, ct)
                : null;
            var result = await trigger.PollAsync(new TriggerContext(workflow.TriggerParams, workflow.TriggerCursor, token), ct);
            await SaveAsync(db, workflow, result, ct);
        }
        catch (ConnectionRequiredException ex)
        {
            LogNotConnected(logger, workflowId, ex.ConnectorId);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            LogAlreadyRecorded(logger, workflowId);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogPollFailed(logger, workflowId, ex);
        }
    }

    private async Task SaveAsync(AreaDbContext db, WorkflowEntity workflow, PollResult result, CancellationToken ct)
    {
        if (result.Events.Count == 0 && result.NextCursor == workflow.TriggerCursor)
        {
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = time.GetUtcNow();

        var events = result.Events.DistinctBy(e => e.ExternalId).ToList();
        var externalIds = events.Select(e => e.ExternalId).ToList();
        var known = await db.TriggerEvents
            .Where(e => e.WorkflowId == workflow.Id && externalIds.Contains(e.ExternalId))
            .Select(e => e.ExternalId)
            .ToListAsync(ct);
        var fresh = events.Where(e => !known.Contains(e.ExternalId)).ToList();

        foreach (var e in fresh)
        {
            var triggerEvent = new TriggerEventEntity
            {
                Id = Guid.CreateVersion7(),
                WorkflowId = workflow.Id,
                ExternalId = e.ExternalId,
                Outputs = new Dictionary<string, string>(e.Outputs),
                ReceivedAt = now,
            };
            db.TriggerEvents.Add(triggerEvent);
            db.Runs.Add(new RunEntity
            {
                Id = Guid.CreateVersion7(),
                WorkflowId = workflow.Id,
                TriggerEventId = triggerEvent.Id,
                Status = RunStatus.Pending,
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(ct);

        var updated = await db.Workflows
            .Where(w => w.Id == workflow.Id && w.TriggerRevision == workflow.TriggerRevision)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.TriggerCursor, result.NextCursor), ct);
        if (updated == 0)
        {
            return;
        }

        await transaction.CommitAsync(ct);
        if (fresh.Count > 0)
        {
            LogRunsCreated(logger, fresh.Count, workflow.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not list the workflows to poll.")]
    private static partial void LogListFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Polling the trigger of workflow {WorkflowId} failed.")]
    private static partial void LogPollFailed(ILogger logger, Guid workflowId, Exception ex);

    [LoggerMessage(Level = LogLevel.Debug, Message = "An event of workflow {WorkflowId} was recorded meanwhile, the poll is retried on the next tick.")]
    private static partial void LogAlreadyRecorded(ILogger logger, Guid workflowId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Workflow {WorkflowId} is not polled: its owner has not connected '{Service}'.")]
    private static partial void LogNotConnected(ILogger logger, Guid workflowId, string service);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} new run(s) queued for workflow {WorkflowId}.")]
    private static partial void LogRunsCreated(ILogger logger, int count, Guid workflowId);
}
