using System.Reflection;
using JobTrail.Api.Health;
using JobTrail.Api.Spa;
using JobTrail.Infrastructure;
using JobTrail.Infrastructure.Persistence;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiHealthChecks();
builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info = new OpenApiInfo { Title = "JobTrail API", Version = "v1" };
    return Task.CompletedTask;
}));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapApiHealthChecks();
app.MapSpa();

// The build generates openapi/jobtrail.json by starting this app through GetDocument.Insider.
// That run must not touch the data directory (it does not exist on CI runners).
if (Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
{
    await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point; public for integration tests.</summary>
public partial class Program;
