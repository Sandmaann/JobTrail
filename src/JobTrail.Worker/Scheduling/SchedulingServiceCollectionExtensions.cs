using JobTrail.Application.Scheduling;
using JobTrail.Worker.Jobs;
using Microsoft.Extensions.Options;

namespace JobTrail.Worker.Scheduling;

public static class SchedulingServiceCollectionExtensions
{
    public static IServiceCollection AddScheduling(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<WorkerOptions>()
            .Bind(configuration.GetSection(WorkerOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<WorkerOptions>, WorkerOptionsValidator>();

        services.AddSingleton<SchedulerHeartbeat>();
        services.AddScoped<IScheduledJob, HeartbeatJob>();
        services.AddScoped<IScheduledJob, AiLogRetentionJob>();
        services.AddScoped<IScheduledJob, ActivityLogRetentionJob>();
        services.AddScoped<IScheduledJob, DatabaseBackupJob>();
        services.AddScoped<IScheduledJob, FetchPostingsJob>();
        services.AddScoped<IScheduledJob, ScorePostingsJob>();
        services.AddScoped<IScheduledJob, ResearchPostingsJob>();
        services.AddScoped<IScheduledJob, FetchAlertMailsJob>();
        services.AddScoped<IScheduledJob, ReprocessAlertMailsJob>();
        services.AddHostedService<SchedulerService>();

        return services;
    }
}
