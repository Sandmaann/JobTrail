using JobTrail.Infrastructure;
using JobTrail.Worker.Database;
using JobTrail.Worker.Scheduling;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DatabaseReadiness>();
builder.Services.AddHostedService<DatabaseReadinessService>();
builder.Services.AddScheduling(builder.Configuration);

var host = builder.Build();

await host.RunAsync();
