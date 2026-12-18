using JobTrail.Application.Activity;
using JobTrail.Application.Backups;
using JobTrail.Application.Budgets;
using JobTrail.Application.Documents;
using JobTrail.Application.Pdf;
using JobTrail.Application.Persistence;
using JobTrail.Application.Places;
using JobTrail.Application.Research;
using JobTrail.Infrastructure.Ai;
using JobTrail.Infrastructure.Backups;
using JobTrail.Infrastructure.Mail;
using JobTrail.Infrastructure.Pdf;
using JobTrail.Infrastructure.Persistence;
using JobTrail.Infrastructure.Places;
using JobTrail.Infrastructure.Sources;
using JobTrail.Infrastructure.Storage;
using JobTrail.Infrastructure.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobTrail.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers infrastructure services shared by the Api and the Worker.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<DataDirectory>();
        services.AddOptions<DocumentsOptions>().Bind(configuration.GetSection(DocumentsOptions.SectionName));
        services.AddSingleton<IDocumentStorage, FileSystemDocumentStorage>();
        services.AddOptions<BackupOptions>()
            .Bind(configuration.GetSection(BackupOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IDatabaseBackup, SqliteDatabaseBackup>();
        services.AddSingleton<IPdfTemplateEngine, PdfPigTemplateEngine>();
        services.AddSingleton<IPdfMerger, PdfPigMerger>();
        services.AddSingleton<IPlaceDirectory, GeoNamesPlaceDirectory>();
        services.AddOptions<ActivityOptions>()
            .Bind(configuration.GetSection(ActivityOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AiBudgetOptions>()
            .Bind(configuration.GetSection(AiBudgetOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<ResearchOptions>()
            .Bind(configuration.GetSection(ResearchOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddDbContext<JobTrailDbContext>((sp, options) =>
            options.UseSqlite(SqliteConnectionStrings.ForDataDirectory(sp.GetRequiredService<DataDirectory>().Path)));
        services.AddScoped<IJobTrailDbContext>(sp => sp.GetRequiredService<JobTrailDbContext>());
        services.AddScoped<IDatabaseMigrator, DatabaseMigrator>();

        services.AddAi(configuration);
        WebPageFetcher.Register(services);
        services.AddJobSources(configuration);
        services.AddMailbox(configuration);

        return services;
    }
}
