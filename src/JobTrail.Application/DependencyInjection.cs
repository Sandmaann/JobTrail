using JobTrail.Application.Activity;
using JobTrail.Application.Ai;
using JobTrail.Application.Applications;
using JobTrail.Application.Budgets;
using JobTrail.Application.Calendar;
using JobTrail.Application.Capture;
using JobTrail.Application.Companies;
using JobTrail.Application.CoverLetters;
using JobTrail.Application.Documents;
using JobTrail.Application.Import;
using JobTrail.Application.Mail;
using JobTrail.Application.Places;
using JobTrail.Application.Postings;
using JobTrail.Application.Replies;
using JobTrail.Application.Research;
using JobTrail.Application.Salary;
using JobTrail.Application.Scoring;
using JobTrail.Application.Search;
using JobTrail.Application.ServerLogs;
using JobTrail.Application.Sources;
using JobTrail.Application.Tokens;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JobTrail.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the application services. <see cref="Persistence.IJobTrailDbContext"/>, <see cref="IAiProvider"/>,
    /// <see cref="IWebPageFetcher"/> and
    /// <see cref="AiOptions"/>, <see cref="ActivityOptions"/> and <see cref="ResearchOptions"/> come from Infrastructure.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICompanyService, CompanyService>();
        services.AddScoped<IJobApplicationService, JobApplicationService>();
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<IJobPostingService, JobPostingService>();
        services.AddSingleton<PlaceService>();
        services.AddScoped<ITrackerImportService, TrackerImportService>();
        services.AddScoped<IAiClient, AiClient>();
        services.AddScoped<IAiLogService, AiLogService>();
        services.AddScoped<IServerLogService, ServerLogService>();
        services.AddScoped<IPostingExtractor, PostingExtractor>();
        services.AddScoped<IPostingPageLoader, PostingPageLoader>();
        services.AddScoped<ICaptureService, CaptureService>();
        services.AddScoped<ActivityScope>();
        services.AddScoped<IActivityRecorder, ActivityRecorder>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IApiTokenService, ApiTokenService>();
        services.AddScoped<ISearchProfileService, SearchProfileService>();
        services.AddScoped<ICoverLetterProfileService, CoverLetterProfileService>();
        services.AddScoped<ICoverLetterService, CoverLetterService>();
        services.AddScoped<ICoverLetterLayoutService, CoverLetterLayoutService>();
        services.AddScoped<ICoverLetterPdfService, CoverLetterPdfService>();
        services.AddScoped<IReplyDraftService, ReplyDraftService>();
        services.AddScoped<IMasterDocumentService, MasterDocumentService>();
        services.AddScoped<IDocumentPackageService, DocumentPackageService>();
        services.AddScoped<IDocumentSettingsService, DocumentSettingsService>();
        services.AddScoped<IPostingIntake, PostingIntake>();
        services.AddScoped<IPostingFetcher, PostingFetcher>();
        services.AddScoped<IScoringService, ScoringService>();
        services.AddScoped<IPostingResearchService, PostingResearchService>();
        services.AddScoped<IPostingSearchService, PostingSearchService>();
        services.AddScoped<ISalaryEstimateService, SalaryEstimateService>();
        services.AddScoped<AiBudgetService>();
        services.AddScoped<IAiBudgetService>(sp => sp.GetRequiredService<AiBudgetService>());
        services.AddScoped<IAiBudgets>(sp => sp.GetRequiredService<AiBudgetService>());
        services.AddScoped<IMailSettingsService, MailSettingsService>();
        services.AddScoped<IAlertMailFetcher, AlertMailFetcher>();
        services.AddScoped<IAlertMailProcessor, AlertMailProcessor>();
        return services;
    }
}
