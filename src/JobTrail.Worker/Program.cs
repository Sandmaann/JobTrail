using JobTrail.Infrastructure;
using JobTrail.Worker.Database;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DatabaseReadiness>();
builder.Services.AddHostedService<DatabaseReadinessService>();

var host = builder.Build();

await host.RunAsync();
