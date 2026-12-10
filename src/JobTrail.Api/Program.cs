using JobTrail.Infrastructure;
using JobTrail.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);

await app.RunAsync();

/// <summary>Entry point; public for integration tests.</summary>
public partial class Program;
