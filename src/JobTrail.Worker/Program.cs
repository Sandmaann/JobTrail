using JobTrail.Application;
using JobTrail.Infrastructure;
using JobTrail.Worker.Database;
using JobTrail.Worker.Health;
using JobTrail.Worker.Scheduling;

// A slim web host: the worker only serves /health (internal port, not published by compose).
var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DatabaseReadiness>();
builder.Services.AddHostedService<DatabaseReadinessService>();
builder.Services.AddScheduling(builder.Configuration);
builder.Services.AddSingleton<SchedulerHealthCheck>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadyHealthCheck>(DatabaseReadyHealthCheck.Name)
    .AddCheck<SchedulerHealthCheck>(SchedulerHealthCheck.Name);

var app = builder.Build();

app.MapHealthChecks("/health");

await app.RunAsync();

/// <summary>Entry point; public for integration tests.</summary>
public partial class Program;
