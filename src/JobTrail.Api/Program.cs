using System.Reflection;
using JobTrail.Api.Auth;
using JobTrail.Api.Health;
using JobTrail.Api.Spa;
using JobTrail.Infrastructure;
using JobTrail.Infrastructure.Persistence;
using JobTrail.Infrastructure.Storage;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// The build generates openapi/jobtrail.json by starting this app through GetDocument.Insider.
// That run must not touch the real data directory (it does not exist on CI runners): no migration,
// and anything that starts with the host (such as the Data Protection key ring) uses a temporary folder.
var isGeneratingOpenApiDocument = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";
if (isGeneratingOpenApiDocument)
{
    builder.Configuration[$"{StorageOptions.SectionName}:{nameof(StorageOptions.DataDirectory)}"] =
        Path.Combine(Path.GetTempPath(), "jobtrail-openapi");
}

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAuth();
builder.Services.AddProblemDetails();
builder.Services.AddApiHealthChecks();
builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info = new OpenApiInfo { Title = "JobTrail API", Version = "v1" };
    return Task.CompletedTask;
}));

var app = builder.Build();

// Order matters: static files first (public app shell), then routing, so fallback endpoints do not shadow files.
app.UseSpaStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.MapApiHealthChecks();
app.MapAuthEndpoints();
app.MapSpaFallback();

if (!isGeneratingOpenApiDocument)
{
    await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point; public for integration tests.</summary>
public partial class Program;
