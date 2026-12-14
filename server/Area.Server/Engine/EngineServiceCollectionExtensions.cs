using Area.Core.Engine;
using Area.Core.Workflows;
using Area.Server.Hooks;
using Area.Server.Worker;

namespace Area.Server.Engine;

public static class EngineServiceCollectionExtensions
{
    public static IServiceCollection AddEngine(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<EngineOptions>(config.GetSection(EngineOptions.Section));
        services.AddSingleton<WorkflowValidator>();
        services.AddSingleton<WorkflowEngine>();
        services.AddHostedService<HookScheduler>();
        services.AddHostedService<RunWorker>();
        return services;
    }
}
