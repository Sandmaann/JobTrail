using System.Reflection;
using System.Text.Json.Serialization;
using JobTrail.Api.Activity;
using JobTrail.Api.Ai;
using JobTrail.Api.Applications;
using JobTrail.Api.Auth;
using JobTrail.Api.Budgets;
using JobTrail.Api.Calendar;
using JobTrail.Api.Capture;
using JobTrail.Api.Companies;
using JobTrail.Api.CoverLetters;
using JobTrail.Api.Documents;
using JobTrail.Api.Errors;
using JobTrail.Api.Health;
using JobTrail.Api.Import;
using JobTrail.Api.Mail;
using JobTrail.Api.Mcp;
using JobTrail.Api.Replies;
using JobTrail.Api.Search;
using JobTrail.Api.Security;
using JobTrail.Api.ServerLogs;
using JobTrail.Api.Sources;
using JobTrail.Api.Spa;
using JobTrail.Api.Tokens;
using JobTrail.Api.Updates;
using JobTrail.Application;
using JobTrail.Domain.ServerLogs;
using JobTrail.Infrastructure;
using JobTrail.Infrastructure.Logging;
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
builder.Services.AddApplication();
builder.Services.AddReverseProxy(builder.Configuration);
builder.Services.AddAuth();
builder.Services.AddJobTrailMcpServer();
builder.Services.AddServerLog(builder.Configuration, ServerLogSource.App);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ServiceExceptionHandler>();

// Unreadable request bodies raise BadHttpRequestException, so they get the same problem response as other errors.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    // Enums as text and numbers only as numbers keep the API contract (and the generated client types) strict.
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddApiHealthChecks();
GitHubReleaseCheck.Register(builder.Services, builder.Configuration);
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info = new OpenApiInfo { Title = "JobTrail API", Version = "v1" };
        return Task.CompletedTask;
    });
    // XML comments carry the build platform's line endings; keep the committed document the same on Windows and Linux.
    options.AddSchemaTransformer((schema, _, _) =>
    {
        schema.Description = schema.Description?.ReplaceLineEndings("\n");
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.UseReverseProxy();
app.UseSecurityHeaders();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Validation, not-found and conflict responses are expected outcomes, not errors worth logging.
    SuppressDiagnosticsCallback = context => ServiceExceptionHandler.IsExpected(context.Exception),
});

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
app.MapCompanyEndpoints();
app.MapApplicationEndpoints();
app.MapCalendarEndpoints();
app.MapImportEndpoints();
app.MapAiEndpoints();
app.MapServiceStatusEndpoints();
app.MapVersionEndpoint();
app.MapCaptureEndpoints();
app.MapActivityEndpoints();
app.MapApiTokenEndpoints();
app.MapSearchProfileEndpoints();
app.MapCoverLetterProfileEndpoints();
app.MapCoverLetterEndpoints();
app.MapCoverLetterLayoutEndpoints();
app.MapReplyEndpoints();
app.MapMasterDocumentEndpoints();
app.MapDocumentPackageEndpoints();
app.MapDocumentSettingsEndpoints();
app.MapSourceEndpoints();
app.MapBudgetEndpoints();
app.MapMailEndpoints();
app.MapServerLogEndpoints();
app.MapJobTrailMcpServer();
app.MapSpaFallback();

if (!isGeneratingOpenApiDocument)
{
    await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
}

await app.RunAsync();

/// <summary>Entry point; public for integration tests.</summary>
public partial class Program;
