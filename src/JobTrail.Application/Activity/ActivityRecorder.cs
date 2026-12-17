using System.Globalization;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Companies;
using JobTrail.Domain.CoverLetters;
using JobTrail.Domain.Documents;
using JobTrail.Domain.Postings;
using JobTrail.Domain.Search;
using JobTrail.Domain.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace JobTrail.Application.Activity;

/// <summary>Writes activity entries for the changes about to be saved. Called by the DbContext before each save.</summary>
public interface IActivityRecorder
{
    Task RecordAsync(DbContext context, CancellationToken cancellationToken);
}

/// <summary>
/// The one place where activity is recorded: one entry per added, changed or deleted record of the tracked types.
/// Fields that hold no information for the user (keys, normalized names) are left out.
/// </summary>
internal sealed class ActivityRecorder(ActivityScope scope, TimeProvider time) : IActivityRecorder
{
    // Scores are written by the worker for every new posting and would flood the log.
    private static readonly HashSet<string> IgnoredFields =
    [
        "Id",
        nameof(Company.NormalizedName),
        nameof(Company.Aliases),
        nameof(JobPosting.Score),
        nameof(JobPosting.ScoreReasoning),
        nameof(JobPosting.ScoreGaps),
        nameof(JobPosting.ScoredAt),
        nameof(JobPosting.FilterReason),
        nameof(JobPosting.FilterDetail),
        nameof(JobApplication.CoverLetter),
        nameof(JobApplication.CoverLetterUpdatedAt),
        nameof(JobPosting.EstimatedSalaryMin),
        nameof(JobPosting.EstimatedSalaryMax),
        nameof(JobPosting.SalaryEstimateReasoning),
        nameof(JobPosting.SalaryEstimateSources),
        nameof(JobPosting.SalaryEstimatedAt),
    ];

    public async Task RecordAsync(DbContext context, CancellationToken cancellationToken)
    {
        if (scope.Suppressed)
        {
            return;
        }

        var changed = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (changed.Count == 0)
        {
            return;
        }

        var names = new NameLookup(context);
        var now = time.GetUtcNow();
        var drafts = new List<Draft>();
        foreach (var entry in changed)
        {
            if (await DraftAsync(entry, changed, names, cancellationToken) is { } draft)
            {
                drafts.Add(draft);
            }
        }

        foreach (var sighting in changed.Where(e => e is { Entity: Sighting, State: EntityState.Added }))
        {
            await AddSightingAsync((Sighting)sighting.Entity, changed, drafts, names, cancellationToken);
        }

        context.AddRange(drafts.Select(d => new ActivityEntry(
            now, d.Action, d.Area, d.EntityType, d.EntityId, d.DisplayName, d.ApplicationId, d.CompanyId, d.Changes)));
    }

    private async Task<Draft?> DraftAsync(EntityEntry entry, List<EntityEntry> changed, NameLookup names, CancellationToken cancellationToken)
    {
        switch (entry.Entity)
        {
            case Company company:
                return Describe(entry, ActivityArea.Company, company.Id, company.Name, null, company.Id);
            case Contact contact:
                return Describe(entry, ActivityArea.Contact, contact.Id, contact.Name, null, contact.CompanyId);
            case JobPosting posting:
                return Describe(entry, ActivityArea.Posting, posting.Id, posting.Title, null, posting.CompanyId);
            case JobApplication application:
                return Describe(entry, ActivityArea.Application, application.Id,
                    await names.ApplicationAsync(application, cancellationToken), application.Id, application.CompanyId);
            case HistoryEntry history:
                // deleted together with its application: the application's entry says it all
                if (entry.State == EntityState.Deleted
                    && changed.Any(e => e is { Entity: JobApplication a, State: EntityState.Deleted } && a.Id == history.ApplicationId))
                {
                    return null;
                }

                var (applicationName, companyId) = await names.ApplicationByIdAsync(history.ApplicationId, cancellationToken);
                return Describe(entry, ActivityArea.HistoryEntry, history.Id,
                    $"{applicationName}: {history.Type}", history.ApplicationId, companyId);
            case SearchProfile profile:
                return Describe(entry, ActivityArea.SearchProfile, profile.Id, null, null, null);
            case CoverLetterProfile profile:
                return Describe(entry, ActivityArea.CoverLetterProfile, profile.Id, null, null, null);
            case CoverLetterLayout layout:
                // uploads create the layout too; they are logged as files
                return entry.State == EntityState.Modified && entry.Property(nameof(CoverLetterLayout.Settings)).IsModified
                    ? new Draft(ActivityArea.CoverLetterLayout, nameof(CoverLetterLayout), layout.Id, null, null, null)
                    {
                        Action = ActivityAction.Changed,
                    }
                    : null;
            case CoverLetterLayoutFile file:
                return DescribeLayoutFile(entry, file, changed);
            case DocumentPackage package:
                var (packageApplication, packageCompany) = await names.ApplicationByIdAsync(package.ApplicationId, cancellationToken);
                return Describe(entry, ActivityArea.DocumentPackage, package.Id, packageApplication, package.ApplicationId, packageCompany);
            case PackageFile { Kind: PackageFileKind.Upload } file when entry.State == EntityState.Added:
                return await DescribePackageUploadAsync(entry, file, names, cancellationToken);
            case MasterDocument document:
                return Describe(entry, ActivityArea.MasterDocument, document.Id, document.Name, null, null);
            case MasterDocumentVersion version:
                return DescribeNewVersion(entry, version, changed);
            case ApiToken token:
                // creation, revocation and changed MCP functions; "last used" updates are not activity
                return entry.State switch
                {
                    EntityState.Added => new Draft(ActivityArea.ApiToken, nameof(ApiToken), token.Id, token.Name, null, null)
                    {
                        Action = ActivityAction.Created,
                    },
                    EntityState.Modified when entry.Property(nameof(ApiToken.RevokedAt)) is { IsModified: true, OriginalValue: null }
                        => new Draft(ActivityArea.ApiToken, nameof(ApiToken), token.Id, token.Name, null, null)
                        {
                            Action = ActivityAction.Revoked,
                        },
                    EntityState.Modified when entry.Property(nameof(ApiToken.McpFunctions)) is { IsModified: true } functions
                        && Format(functions.OriginalValue) != Format(functions.CurrentValue)
                        => new Draft(ActivityArea.ApiToken, nameof(ApiToken), token.Id, token.Name, null, null)
                        {
                            Action = ActivityAction.Changed,
                            Changes =
                            {
                                new ActivityChange(
                                    nameof(ApiToken.McpFunctions), Format(functions.OriginalValue), Format(functions.CurrentValue)),
                            },
                        },
                    _ => null,
                };
            default:
                return null;
        }
    }

    private Draft? Describe(EntityEntry entry, ActivityArea area, Guid id, string? name, Guid? applicationId, Guid? companyId)
    {
        var draft = new Draft(area, entry.Metadata.ClrType.Name, id, name, applicationId, companyId);
        switch (entry.State)
        {
            case EntityState.Added:
                draft.Action = scope.CreatedAction ?? ActivityAction.Created;
                return draft;
            case EntityState.Deleted:
                draft.Action = ActivityAction.Deleted;
                return draft;
        }

        var changes = entry.Properties
            .Where(p => p.IsModified && !p.Metadata.IsShadowProperty() && !IgnoredFields.Contains(p.Metadata.Name))
            .Select(p => new ActivityChange(p.Metadata.Name, Format(p.OriginalValue), Format(p.CurrentValue)))
            .Where(c => c.OldValue != c.NewValue)
            .ToList();
        if (changes.Count == 0)
        {
            return null;
        }

        draft.Changes.AddRange(changes);
        draft.Action = changes switch
        {
            [{ Field: "ArchivedAt", NewValue: not null }] => ActivityAction.Archived,
            [{ Field: "ArchivedAt", NewValue: null }] => ActivityAction.Restored,
            _ when changes.Any(c => c.Field == "Status") => ActivityAction.StatusChanged,
            _ => ActivityAction.Changed,
        };
        return draft;
    }

    /// <summary>A new, replaced or removed file is a change of the cover letter layout.</summary>
    private static Draft? DescribeLayoutFile(EntityEntry entry, CoverLetterLayoutFile file, List<EntityEntry> changed)
    {
        var deleted = entry.State == EntityState.Deleted;
        if (entry.State == EntityState.Modified || (deleted && Other(EntityState.Added) is not null))
        {
            return null;
        }

        return new Draft(ActivityArea.CoverLetterLayout, nameof(CoverLetterLayout), file.CoverLetterLayoutId, null, null, null)
        {
            Action = ActivityAction.Changed,
            Changes =
            {
                deleted
                    ? new ActivityChange(file.Slot.ToString(), file.FileName, null)
                    : new ActivityChange(file.Slot.ToString(), Other(EntityState.Deleted)?.FileName, file.FileName),
            },
        };

        CoverLetterLayoutFile? Other(EntityState state) =>
            changed.Where(e => e.State == state).Select(e => e.Entity).OfType<CoverLetterLayoutFile>().FirstOrDefault(f => f.Slot == file.Slot);
    }

    /// <summary>An own file put into a package is a change of the package; the other files come with its creation.</summary>
    private static async Task<Draft?> DescribePackageUploadAsync(
        EntityEntry entry, PackageFile file, NameLookup names, CancellationToken cancellationToken)
    {
        var package = entry.Context.ChangeTracker.Entries<DocumentPackage>()
            .Select(e => e.Entity).FirstOrDefault(p => p.Id == file.DocumentPackageId);
        if (package is null)
        {
            return null;
        }

        var (name, companyId) = await names.ApplicationByIdAsync(package.ApplicationId, cancellationToken);
        return new Draft(ActivityArea.DocumentPackage, nameof(DocumentPackage), package.Id, name, package.ApplicationId, companyId)
        {
            Action = ActivityAction.Changed,
            Changes = { new ActivityChange("File", null, file.FileName) },
        };
    }

    /// <summary>A new version of an existing master document is a change of that document; the first comes with its creation.</summary>
    private static Draft? DescribeNewVersion(EntityEntry entry, MasterDocumentVersion version, List<EntityEntry> changed)
    {
        if (entry.State != EntityState.Added
            || changed.Any(e => e is { Entity: MasterDocument d, State: EntityState.Added } && d.Id == version.MasterDocumentId))
        {
            return null;
        }

        var document = changed.Select(e => e.Entity).OfType<MasterDocument>().FirstOrDefault(d => d.Id == version.MasterDocumentId)
            ?? entry.Context.ChangeTracker.Entries<MasterDocument>().Select(e => e.Entity).FirstOrDefault(d => d.Id == version.MasterDocumentId);
        return new Draft(ActivityArea.MasterDocument, nameof(MasterDocument), version.MasterDocumentId, document?.Name, null, null)
        {
            Action = ActivityAction.Changed,
            Changes =
            {
                new ActivityChange("Version", version.Number > 1 ? Format(version.Number - 1) : null, Format(version.Number)),
            },
        };
    }

    /// <summary>A new sighting of an existing posting is a change of that posting.</summary>
    private async Task AddSightingAsync(
        Sighting sighting, List<EntityEntry> changed, List<Draft> drafts, NameLookup names, CancellationToken cancellationToken)
    {
        if (changed.Any(e => e is { Entity: JobPosting p, State: EntityState.Added } && p.Id == sighting.JobPostingId))
        {
            return;
        }

        var change = new ActivityChange("Sighting", null, sighting.Url is null ? sighting.Source : $"{sighting.Source}: {sighting.Url}");
        var draft = drafts.FirstOrDefault(d => d.Area == ActivityArea.Posting && d.EntityId == sighting.JobPostingId);
        if (draft is null)
        {
            var (title, companyId) = await names.PostingAsync(sighting.JobPostingId, cancellationToken);
            draft = new Draft(ActivityArea.Posting, nameof(JobPosting), sighting.JobPostingId, title, null, companyId)
            {
                Action = ActivityAction.Changed,
            };
            drafts.Add(draft);
        }

        draft.Changes.Add(change);
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        string s => string.IsNullOrEmpty(s) ? null : s,
        DateTimeOffset d => d.ToString("O", CultureInfo.InvariantCulture),
        IEnumerable<string> list => list.Any() ? string.Join(", ", list) : null,
        IEnumerable<McpFunction> functions => functions.Any() ? string.Join(", ", functions) : null,
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString(),
    };

    private sealed class Draft(ActivityArea area, string entityType, Guid entityId, string? displayName, Guid? applicationId, Guid? companyId)
    {
        public ActivityAction Action { get; set; }

        public ActivityArea Area { get; } = area;

        public string EntityType { get; } = entityType;

        public Guid EntityId { get; } = entityId;

        public string? DisplayName { get; } = displayName;

        public Guid? ApplicationId { get; } = applicationId;

        public Guid? CompanyId { get; } = companyId;

        public List<ActivityChange> Changes { get; } = [];
    }

    /// <summary>Names of related records, from the tracked entities first, then from the database (archived included).</summary>
    private sealed class NameLookup(DbContext context)
    {
        private readonly Dictionary<Guid, string?> _companies = [];

        public async Task<string?> CompanyAsync(Guid id, CancellationToken cancellationToken)
        {
            if (_companies.TryGetValue(id, out var cached))
            {
                return cached;
            }

            var name = context.ChangeTracker.Entries<Company>().FirstOrDefault(e => e.Entity.Id == id)?.Entity.Name
                ?? await context.Set<Company>().IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
            _companies[id] = name;
            return name;
        }

        public async Task<(string? Title, Guid? CompanyId)> PostingAsync(Guid id, CancellationToken cancellationToken)
        {
            var tracked = context.ChangeTracker.Entries<JobPosting>().FirstOrDefault(e => e.Entity.Id == id)?.Entity;
            if (tracked is not null)
            {
                return (tracked.Title, tracked.CompanyId);
            }

            var posting = await context.Set<JobPosting>().IgnoreQueryFilters().Where(p => p.Id == id)
                .Select(p => new { p.Title, p.CompanyId }).FirstOrDefaultAsync(cancellationToken);
            return (posting?.Title, posting?.CompanyId);
        }

        public Task<string> ApplicationAsync(JobApplication application, CancellationToken cancellationToken) =>
            ApplicationAsync(application.CompanyId, application.JobPostingId, cancellationToken);

        public async Task<(string? Name, Guid? CompanyId)> ApplicationByIdAsync(Guid id, CancellationToken cancellationToken)
        {
            var tracked = context.ChangeTracker.Entries<JobApplication>().FirstOrDefault(e => e.Entity.Id == id)?.Entity;
            if (tracked is not null)
            {
                return (await ApplicationAsync(tracked, cancellationToken), tracked.CompanyId);
            }

            var application = await context.Set<JobApplication>().IgnoreQueryFilters().Where(a => a.Id == id)
                .Select(a => new { a.CompanyId, a.JobPostingId }).FirstOrDefaultAsync(cancellationToken);
            return application is null
                ? (null, null)
                : (await ApplicationAsync(application.CompanyId, application.JobPostingId, cancellationToken), application.CompanyId);
        }

        private async Task<string> ApplicationAsync(Guid companyId, Guid? postingId, CancellationToken cancellationToken)
        {
            var company = await CompanyAsync(companyId, cancellationToken) ?? "?";
            if (postingId is not { } id)
            {
                return company;
            }

            var (title, _) = await PostingAsync(id, cancellationToken);
            return title is null ? company : $"{company} – {title}";
        }
    }
}
