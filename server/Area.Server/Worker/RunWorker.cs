using Area.Core.Engine;
using Area.Server.Engine;
using Area.Server.Features.Connections;
using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Area.Server.Worker;

public sealed partial class RunWorker(
    IServiceScopeFactory scopes,
    WorkflowEngine engine,
    TimeProvider time,
    IOptions<EngineOptions> options,
    ILogger<RunWorker> logger) : BackgroundService
{
    private const int ClaimCandidates = 10;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool worked;
            try
            {
                worked = await RunNextAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogWorkerFailed(logger, ex);
                worked = false;
            }

            if (!worked)
            {
                await Task.Delay(options.Value.WorkerIdleDelay, time, stoppingToken);
            }
        }
    }

    public async Task<bool> RunNextAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AreaDbContext>();

        var runId = await ClaimAsync(db, ct);
        if (runId is null)
        {
            return false;
        }

        var run = await db.Runs.FirstAsync(r => r.Id == runId, ct);
        var workflow = await db.Workflows.AsNoTracking().Include(w => w.Nodes).FirstOrDefaultAsync(w => w.Id == run.WorkflowId, ct);
        var triggerEvent = await db.TriggerEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == run.TriggerEventId, ct);
        if (workflow is null || triggerEvent is null)
        {
            return true;
        }

        var tokens = scope.ServiceProvider.GetRequiredService<ConnectionTokens>().For(workflow.UserId);
        var result = await engine.RunAsync(workflow.ToWorkflow(), triggerEvent.Outputs, run.Id, tokens, ct);

        run.Nodes.AddRange(result.Nodes.Select((node, position) => new NodeRunEntity
        {
            RunId = run.Id,
            Position = position,
            NodeId = node.NodeId,
            Status = node.Succeeded ? RunStatus.Succeeded : RunStatus.Failed,
            Outputs = new Dictionary<string, string>(node.Outputs),
            Error = node.Error,
        }));
        run.Status = result.Succeeded ? RunStatus.Succeeded : RunStatus.Failed;
        run.FinishedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        LogRunFinished(logger, run.Id, workflow.Name, run.Status);
        return true;
    }

    private async Task<Guid?> ClaimAsync(AreaDbContext db, CancellationToken ct)
    {
        var candidates = await db.Runs
            .Where(r => r.Status == RunStatus.Pending)
            .OrderBy(r => r.CreatedAt)
            .Select(r => r.Id)
            .Take(ClaimCandidates)
            .ToListAsync(ct);

        foreach (var id in candidates)
        {
            DateTimeOffset? now = time.GetUtcNow();
            var claimed = await db.Runs
                .Where(r => r.Id == id && r.Status == RunStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RunStatus.Running).SetProperty(r => r.StartedAt, now), ct);
            if (claimed == 1)
            {
                return id;
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The run worker failed.")]
    private static partial void LogWorkerFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Run {RunId} of workflow '{Workflow}' finished: {Status}.")]
    private static partial void LogRunFinished(ILogger logger, Guid runId, string workflow, string status);
}
