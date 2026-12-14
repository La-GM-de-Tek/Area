using System.Security.Claims;
using Area.Core.Workflows;
using Area.Server.Features.Auth;
using Area.Server.Infra;
using Area.Server.Infra.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Area.Server.Features.Workflows;

public static class WorkflowEndpoints
{
    private const int MaxNameLength = 100;

    public static IEndpointRouteBuilder MapWorkflows(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/workflows").WithTags("Workflows").RequireAuthorization();
        group.MapGet(string.Empty, List).WithName("ListWorkflows");
        group.MapPost(string.Empty, Create).WithName("CreateWorkflow");
        group.MapGet("/{id:guid}", Get).WithName("GetWorkflow");
        group.MapPut("/{id:guid}", Update).WithName("UpdateWorkflow");
        group.MapPatch("/{id:guid}", SetEnabled).WithName("PatchWorkflow");
        group.MapDelete("/{id:guid}", Delete).WithName("DeleteWorkflow");
        return app;
    }

    private static async Task<Ok<List<WorkflowDto>>> List(ClaimsPrincipal user, AreaDbContext db, CancellationToken ct)
    {
        var userId = user.UserId();
        var workflows = await db.Workflows
            .AsNoTracking()
            .Include(w => w.Nodes)
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.CreatedAt)
            .ToListAsync(ct);
        return TypedResults.Ok(workflows.Select(WorkflowDto.From).ToList());
    }

    private static async Task<Results<Ok<WorkflowDto>, NotFound>> Get(
        Guid id, ClaimsPrincipal user, AreaDbContext db, CancellationToken ct) =>
        await Find(db, user, id, ct) is { } workflow ? TypedResults.Ok(WorkflowDto.From(workflow)) : TypedResults.NotFound();

    private static async Task<Results<Created<WorkflowDto>, ValidationProblem>> Create(
        WorkflowInput input,
        ClaimsPrincipal user,
        AreaDbContext db,
        WorkflowValidator validator,
        TimeProvider time,
        CancellationToken ct)
    {
        if (!TryParse(input, validator, out var workflow, out var errors))
        {
            return TypedResults.ValidationProblem(errors);
        }

        var now = time.GetUtcNow();
        var entity = new WorkflowEntity
        {
            Id = Guid.CreateVersion7(),
            UserId = user.UserId(),
            Name = input.Name!.Trim(),
            Enabled = input.Enabled ?? true,
            TriggerType = string.Empty,
            CreatedAt = now,
            UpdatedAt = now,
        };
        entity.Define(workflow);
        db.Workflows.Add(entity);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/workflows/{entity.Id}", WorkflowDto.From(entity));
    }

    private static async Task<Results<Ok<WorkflowDto>, NotFound, ValidationProblem>> Update(
        Guid id,
        WorkflowInput input,
        ClaimsPrincipal user,
        AreaDbContext db,
        WorkflowValidator validator,
        TimeProvider time,
        CancellationToken ct)
    {
        if (!TryParse(input, validator, out var workflow, out var errors))
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (await Find(db, user, id, ct, tracked: true) is not { } entity)
        {
            return TypedResults.NotFound();
        }

        entity.Name = input.Name!.Trim();
        entity.Enabled = input.Enabled ?? entity.Enabled;
        entity.UpdatedAt = time.GetUtcNow();
        entity.Define(workflow);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(WorkflowDto.From(entity));
    }

    private static async Task<Results<Ok<WorkflowDto>, NotFound, ValidationProblem>> SetEnabled(
        Guid id,
        EnabledInput input,
        ClaimsPrincipal user,
        AreaDbContext db,
        TimeProvider time,
        CancellationToken ct)
    {
        if (input.Enabled is not { } enabled)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["enabled"] = ["Required."] });
        }

        if (await Find(db, user, id, ct, tracked: true) is not { } entity)
        {
            return TypedResults.NotFound();
        }

        entity.Enabled = enabled;
        entity.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(WorkflowDto.From(entity));
    }

    private static async Task<Results<NoContent, NotFound>> Delete(
        Guid id, ClaimsPrincipal user, AreaDbContext db, CancellationToken ct)
    {
        var userId = user.UserId();
        var deleted = await db.Workflows.Where(w => w.Id == id && w.UserId == userId).ExecuteDeleteAsync(ct);
        return deleted > 0 ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    // Another user's workflow is reported as missing, never as forbidden, so ids reveal nothing.
    private static Task<WorkflowEntity?> Find(
        AreaDbContext db, ClaimsPrincipal user, Guid id, CancellationToken ct, bool tracked = false)
    {
        var query = tracked ? db.Workflows : db.Workflows.AsNoTracking();
        var userId = user.UserId();
        return query.Include(w => w.Nodes).FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId, ct);
    }

    private static bool TryParse(
        WorkflowInput input,
        WorkflowValidator validator,
        out Workflow workflow,
        out Dictionary<string, string[]> errors)
    {
        errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        workflow = input.ToWorkflow(errors);

        foreach (var (key, messages) in validator.Validate(workflow))
        {
            errors.TryAdd(key, messages);
        }

        if (string.IsNullOrWhiteSpace(input.Name))
        {
            errors["name"] = ["Required."];
        }
        else if (input.Name.Trim().Length > MaxNameLength)
        {
            errors["name"] = [$"At most {MaxNameLength} characters."];
        }

        return errors.Count == 0;
    }
}
