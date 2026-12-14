using System.Security.Claims;
using System.Text.Json.Serialization;
using Area.Server.Features.Auth;
using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Area.Server.Features.Runs;

public static class RunEndpoints
{
    private const int ListLimit = 100;

    public static IEndpointRouteBuilder MapRuns(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/runs").WithTags("Runs").RequireAuthorization();
        group.MapGet(string.Empty, List).WithName("ListRuns");
        group.MapGet("/{id:guid}", Get).WithName("GetRun");
        return app;
    }

    private static async Task<Ok<List<RunDto>>> List(
        Guid? workflowId, ClaimsPrincipal user, AreaDbContext db, CancellationToken ct)
    {
        IQueryable<RunEntity> query = Owned(db, user).Include(r => r.Nodes);
        if (workflowId is { } id)
        {
            query = query.Where(r => r.WorkflowId == id);
        }

        var runs = await query.OrderByDescending(r => r.CreatedAt).Take(ListLimit).ToListAsync(ct);
        return TypedResults.Ok(runs.Select(RunDto.From).ToList());
    }

    private static async Task<Results<Ok<RunDto>, NotFound>> Get(
        Guid id, ClaimsPrincipal user, AreaDbContext db, CancellationToken ct) =>
        await Owned(db, user).Include(r => r.Nodes).FirstOrDefaultAsync(r => r.Id == id, ct) is { } run
            ? TypedResults.Ok(RunDto.From(run))
            : TypedResults.NotFound();

    // Runs of the user's workflows only: another user's run is reported as missing.
    private static IQueryable<RunEntity> Owned(AreaDbContext db, ClaimsPrincipal user)
    {
        var userId = user.UserId();
        return db.Runs.AsNoTracking().Where(r => db.Workflows.Any(w => w.Id == r.WorkflowId && w.UserId == userId));
    }
}

public sealed record RunDto(
    Guid Id,
    Guid WorkflowId,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? StartedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? FinishedAt,
    IReadOnlyList<NodeRunDto> Nodes)
{
    public static RunDto From(RunEntity run) =>
        new(
            run.Id,
            run.WorkflowId,
            run.Status,
            run.StartedAt,
            run.FinishedAt,
            [.. run.Nodes.OrderBy(n => n.Position).Select(n => new NodeRunDto(n.Id, n.NodeId, n.Status, n.Outputs, n.Error))]);
}

public sealed record NodeRunDto(
    Guid Id,
    string NodeId,
    string Status,
    IReadOnlyDictionary<string, string> Outputs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error);
