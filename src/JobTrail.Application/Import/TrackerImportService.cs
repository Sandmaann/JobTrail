using System.Globalization;
using System.Text.RegularExpressions;
using JobTrail.Application.Activity;
using JobTrail.Application.Common;
using JobTrail.Application.Persistence;
using JobTrail.Domain.Activity;
using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;
using JobTrail.Domain.Companies;
using JobTrail.Domain.Postings;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Application.Import;

/// <summary>
/// Analyses both tracker files, then builds all entities in memory. The preview stops there; the import adds them and
/// saves once, so it is all or nothing.
/// </summary>
internal sealed partial class TrackerImportService(IJobTrailDbContext db, TimeProvider time, ActivityScope activity) : ITrackerImportService
{
    internal const string ImportSource = "Import";
    internal const string UntitledPosting = "Stelle ohne Titel";
    internal const string RecruiterRole = "Recruiter / Vermittler";

    private static readonly Dictionary<string, ApplicationStatus> KnownStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Interesse"] = ApplicationStatus.Preparing,
        ["Beworben"] = ApplicationStatus.Applied,
        ["Gespräch"] = ApplicationStatus.Interview,
        ["Erstgespräch"] = ApplicationStatus.Interview,
        ["Fachinterview"] = ApplicationStatus.TechnicalInterview,
        ["Angebot"] = ApplicationStatus.Offer,
        ["Absage"] = ApplicationStatus.Rejected,
    };

    private static readonly Dictionary<string, HistoryEntryType> KnownTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bewerbung"] = HistoryEntryType.Application,
        ["Mail"] = HistoryEntryType.Mail,
        ["E-Mail"] = HistoryEntryType.Mail,
        ["Email"] = HistoryEntryType.Mail,
        ["Telefonat"] = HistoryEntryType.Call,
        ["Anruf"] = HistoryEntryType.Call,
        ["Gespräch"] = HistoryEntryType.Interview,
        ["Interview"] = HistoryEntryType.Interview,
        ["Angebot"] = HistoryEntryType.Offer,
        ["Absage"] = HistoryEntryType.Rejection,
        ["Notiz"] = HistoryEntryType.Note,
    };

    public async Task<ImportPreview> PreviewAsync(ImportRequest request, CancellationToken cancellationToken) =>
        (await RunAsync(request, cancellationToken)).Preview;

    public async Task<ImportSummary> ImportAsync(ImportRequest request, CancellationToken cancellationToken)
    {
        var run = await RunAsync(request, cancellationToken);
        if (!run.Preview.CanImport)
        {
            throw new ConflictException(ConflictCodes.ImportUnresolved, "The import has file problems or open decisions.");
        }

        var summary = run.Preview.Summary;
        db.Companies.AddRange(run.NewCompanies);
        db.Contacts.AddRange(run.NewContacts);
        db.JobPostings.AddRange(run.NewPostings);
        db.Applications.AddRange(run.NewApplications);
        db.ActivityEntries.Add(new ActivityEntry(time.GetUtcNow(), ActivityAction.Imported, ActivityArea.Import, changes:
        [
            new ActivityChange(nameof(summary.Applications), null, summary.Applications.ToString(CultureInfo.InvariantCulture)),
            new ActivityChange(nameof(summary.HistoryEntries), null, summary.HistoryEntries.ToString(CultureInfo.InvariantCulture)),
            new ActivityChange(nameof(summary.Companies), null, summary.Companies.ToString(CultureInfo.InvariantCulture)),
            new ActivityChange(nameof(summary.Contacts), null, summary.Contacts.ToString(CultureInfo.InvariantCulture)),
            new ActivityChange(nameof(summary.Postings), null, summary.Postings.ToString(CultureInfo.InvariantCulture)),
        ]));
        using (activity.Begin(ActivityAction.Imported))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return summary;
    }

    private sealed record Run(
        ImportPreview Preview,
        List<Company> NewCompanies,
        List<Contact> NewContacts,
        List<JobPosting> NewPostings,
        List<JobApplication> NewApplications);

    /// <summary>Analysis state of one "Bewerbungen" row.</summary>
    private sealed class ApplicationPlan(TrackerApplicationRow row)
    {
        public TrackerApplicationRow Row { get; } = row;
        public string CompanyKey { get; init; } = string.Empty;
        public ApplicationStatus? Status { get; set; }
        public ImportRowAction Action { get; set; } = ImportRowAction.Create;
        public Guid? ExistingApplicationId { get; set; }
        public bool IsDuplicateInFile { get; set; }
        public JobApplication? Application { get; set; }
    }

    private sealed class HistoryPlan(TrackerHistoryRow row)
    {
        public TrackerHistoryRow Row { get; } = row;
        public HistoryEntryType? Type { get; set; }
        public ImportRowAction Action { get; set; } = ImportRowAction.Create;
        public ApplicationPlan? Target { get; set; }
        public List<int> Candidates { get; } = [];
    }

    private async Task<Run> RunAsync(ImportRequest request, CancellationToken cancellationToken)
    {
        var (applicationRows, fileProblems) = TrackerSheets.ReadApplications(request.Applications);
        var historyRows = new List<TrackerHistoryRow>();
        if (request.History is { Length: > 0 } history)
        {
            var (rows, problems) = TrackerSheets.ReadHistory(history);
            historyRows = rows;
            fileProblems.AddRange(problems);
        }

        var companies = await db.Companies.IncludeArchived().ToListAsync(cancellationToken);
        // own names win over aliases of merged companies
        var companiesByKey = companies.Select(c => (Key: c.NormalizedName, Company: c))
            .Concat(companies.SelectMany(c => c.Aliases.Select(a => (Key: a, Company: c))))
            .GroupBy(x => x.Key)
            .ToDictionary(g => g.Key, g => g.First().Company);
        var mappings = new Dictionary<string, ApplicationStatus>(request.StatusMappings ?? new Dictionary<string, ApplicationStatus>(), StringComparer.OrdinalIgnoreCase);

        var applications = await PlanApplicationsAsync(applicationRows, companiesByKey, mappings, cancellationToken);
        var unknownStatuses = applicationRows
            .Select(r => r.Status)
            .OfType<string>()
            .Where(s => !KnownStatuses.ContainsKey(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var histories = PlanHistory(historyRows, applications, request.HistoryAssignments ?? []);

        var builder = new Builder(db, time.GetUtcNow(), companiesByKey);
        await builder.LoadAsync(applications, cancellationToken);
        foreach (var plan in applications.Where(p => p.Action == ImportRowAction.Create))
        {
            builder.BuildApplication(plan);
        }

        foreach (var plan in histories.Where(h => h.Action == ImportRowAction.Create).OrderBy(h => h.Row.Date))
        {
            builder.BuildHistory(plan);
        }

        builder.FinishNextSteps(applications);

        var canImport = fileProblems.Count == 0
            && applications.All(a => a.Action != ImportRowAction.NeedsDecision)
            && histories.All(h => h.Action != ImportRowAction.NeedsDecision);
        var summary = new ImportSummary(
            builder.Companies.Count,
            builder.Contacts.Count,
            builder.Applications.Count,
            builder.Postings.Count,
            builder.HistoryEntries,
            applications.Count(a => a.Action == ImportRowAction.Skip),
            histories.Count(h => h.Action == ImportRowAction.Skip));
        var preview = new ImportPreview(
            summary,
            fileProblems,
            unknownStatuses,
            applications.Select(a => new ImportApplicationRow(
                a.Row.Row,
                a.Row.Company,
                a.Row.Title,
                a.Row.Status,
                a.Status,
                a.Row.AppliedOn,
                a.Action,
                a.Row.Company.Length > 0 && !companiesByKey.ContainsKey(a.CompanyKey),
                a.Row.Problems)).ToList(),
            histories.Select(h => new ImportHistoryRow(
                h.Row.Row,
                h.Row.Date,
                h.Row.Company,
                h.Row.Type,
                h.Type,
                h.Action,
                h.Target?.Row.Row,
                h.Candidates,
                h.Row.Problems)).ToList(),
            canImport);
        return new Run(preview, builder.Companies, builder.Contacts, builder.Postings, builder.Applications);
    }

    private async Task<List<ApplicationPlan>> PlanApplicationsAsync(
        List<TrackerApplicationRow> rows,
        Dictionary<string, Company> companiesByKey,
        Dictionary<string, ApplicationStatus> mappings,
        CancellationToken cancellationToken)
    {
        var existing = await (
            from a in db.Applications.IncludeArchived()
            join p in db.JobPostings.IncludeArchived() on a.JobPostingId equals p.Id into postings
            from p in postings.DefaultIfEmpty()
            select new { a.Id, a.CompanyId, Title = p == null ? null : p.Title, a.AppliedOn })
            .ToListAsync(cancellationToken);
        var existingKeys = existing
            .GroupBy(a => (a.CompanyId, TitleKey(a.Title), a.AppliedOn))
            .ToDictionary(g => g.Key, g => g.First().Id);
        var seenInFile = new HashSet<(string, string, DateOnly?)>();

        var plans = new List<ApplicationPlan>();
        foreach (var row in rows)
        {
            var plan = new ApplicationPlan(row) { CompanyKey = row.Company.Length > 0 ? CompanyName.Normalize(row.Company) : string.Empty };
            plans.Add(plan);
            if (row.Company.Length == 0)
            {
                plan.Action = ImportRowAction.Error;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.MissingCompany, "Firma"));
                continue;
            }

            plan.Status = MapStatus(row, mappings);
            if (plan.Status is null)
            {
                plan.Action = ImportRowAction.NeedsDecision;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.UnknownStatus, "Status", row.Status));
            }

            var titleKey = TitleKey(row.Title);
            if (companiesByKey.TryGetValue(plan.CompanyKey, out var company)
                && existingKeys.TryGetValue((company.Id, titleKey, row.AppliedOn), out var existingId))
            {
                plan.Action = ImportRowAction.Skip;
                plan.ExistingApplicationId = existingId;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.Duplicate));
            }
            else if (!seenInFile.Add((plan.CompanyKey, titleKey, row.AppliedOn)))
            {
                plan.Action = ImportRowAction.Skip;
                plan.IsDuplicateInFile = true;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.Duplicate));
            }
        }

        return plans;
    }

    private static ApplicationStatus? MapStatus(TrackerApplicationRow row, Dictionary<string, ApplicationStatus> mappings)
    {
        if (row.Status is null)
        {
            return row.AppliedOn is null ? ApplicationStatus.Preparing : ApplicationStatus.Applied;
        }

        if (KnownStatuses.TryGetValue(row.Status, out var known))
        {
            return known;
        }

        return mappings.TryGetValue(row.Status, out var mapped) ? mapped : null;
    }

    private static List<HistoryPlan> PlanHistory(
        List<TrackerHistoryRow> rows, List<ApplicationPlan> applications, IReadOnlyList<HistoryAssignment> assignments)
    {
        var plans = new List<HistoryPlan>();
        foreach (var row in rows)
        {
            var plan = new HistoryPlan(row);
            plans.Add(plan);
            if (row.Type is not null)
            {
                if (KnownTypes.TryGetValue(row.Type, out var type))
                {
                    plan.Type = type;
                }
                else
                {
                    plan.Type = HistoryEntryType.Other;
                    row.Problems.Add(new ImportProblem(ImportProblemCodes.UnknownType, "Art", row.Type));
                }
            }
            else
            {
                plan.Type = HistoryEntryType.Other;
            }

            if (row.Company.Length == 0 || row.Date is null)
            {
                plan.Action = ImportRowAction.Error;
                if (row.Company.Length == 0)
                {
                    row.Problems.Add(new ImportProblem(ImportProblemCodes.MissingCompany, "Firma"));
                }

                if (row.Date is null && row.Problems.All(p => p.Code != ImportProblemCodes.InvalidDate))
                {
                    row.Problems.Add(new ImportProblem(ImportProblemCodes.MissingDate, "Datum"));
                }

                continue;
            }

            var companyKey = CompanyName.Normalize(row.Company);
            var candidates = applications
                .Where(a => a.CompanyKey == companyKey && a.Action != ImportRowAction.Error && !a.IsDuplicateInFile)
                .ToList();
            plan.Candidates.AddRange(candidates.Count > 1 ? candidates.Select(c => c.Row.Row) : []);

            if (candidates.Count == 0)
            {
                plan.Action = ImportRowAction.Error;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.NoApplication, "Firma", row.Company));
            }
            else if (candidates.Count == 1)
            {
                plan.Target = candidates[0];
            }
            else if (assignments.FirstOrDefault(a => a.HistoryRow == row.Row) is { } assignment)
            {
                if (assignment.ApplicationRow is null)
                {
                    plan.Action = ImportRowAction.Skip;
                    row.Problems.Add(new ImportProblem(ImportProblemCodes.SkippedByUser));
                }
                else
                {
                    plan.Target = candidates.FirstOrDefault(c => c.Row.Row == assignment.ApplicationRow);
                }
            }

            if (plan.Action == ImportRowAction.Create && plan.Target is null)
            {
                plan.Action = ImportRowAction.NeedsDecision;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.SeveralApplications, "Firma", row.Company));
            }
            else if (plan.Target?.Action == ImportRowAction.NeedsDecision)
            {
                // Imported once the application row's status is mapped.
                plan.Action = ImportRowAction.NeedsDecision;
            }
        }

        return plans;
    }

    private static string TitleKey(string? title) => (title ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>"Name (Role or Company)" → name and the text in brackets.</summary>
    internal static (string Name, string? Bracket) SplitBracket(string text)
    {
        var match = NameWithBracket().Match(text);
        return match.Success ? (match.Groups[1].Value.Trim(), match.Groups[2].Value.Trim()) : (text.Trim(), null);
    }

    /// <summary>Splits "mail@example.com, +49 30 1234" into e-mail and the rest as phone.</summary>
    internal static (string? Email, string? Phone) SplitContactInfo(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, null);
        }

        var email = Email().Match(text);
        var rest = (email.Success ? text.Remove(email.Index, email.Length) : text).Trim(' ', ',', ';', '/', '|');
        return (email.Success ? email.Value : null, rest.Length > 0 ? rest : null);
    }

    [GeneratedRegex(@"^(.+?)\s*\(([^()]+)\)\s*$")]
    private static partial Regex NameWithBracket();

    [GeneratedRegex(@"[^\s,;/|<>]+@[^\s,;/|<>]+\.[^\s,;/|<>]+")]
    private static partial Regex Email();

    /// <summary>Creates entities in memory; companies and contacts are reused within the file and from the database.</summary>
    private sealed class Builder(IJobTrailDbContext db, DateTimeOffset now, Dictionary<string, Company> existingCompanies)
    {
        private readonly Dictionary<string, Company> _newCompanies = [];
        private readonly Dictionary<(Guid, string), Contact> _contacts = [];
        private readonly Dictionary<Guid, JobApplication> _existingApplications = [];
        private readonly Dictionary<Guid, (string? Step, DateOnly? Due)> _existingNextSteps = [];

        public List<Company> Companies { get; } = [];
        public List<Contact> Contacts { get; } = [];
        public List<JobPosting> Postings { get; } = [];
        public List<JobApplication> Applications { get; } = [];
        public int HistoryEntries { get; private set; }

        public async Task LoadAsync(List<ApplicationPlan> plans, CancellationToken cancellationToken)
        {
            var contacts = await db.Contacts.IncludeArchived().ToListAsync(cancellationToken);
            foreach (var contact in contacts)
            {
                _contacts.TryAdd((contact.CompanyId, contact.Name.ToLowerInvariant()), contact);
            }

            var ids = plans.Select(p => p.ExistingApplicationId).OfType<Guid>().Distinct().ToList();
            var existing = await db.Applications.IncludeArchived().Where(a => ids.Contains(a.Id)).ToListAsync(cancellationToken);
            foreach (var application in existing)
            {
                _existingApplications[application.Id] = application;
                _existingNextSteps[application.Id] = (application.NextStep, application.NextStepDue);
            }

            foreach (var plan in plans.Where(p => p.ExistingApplicationId is not null))
            {
                plan.Application = _existingApplications.GetValueOrDefault(plan.ExistingApplicationId!.Value);
            }
        }

        public void BuildApplication(ApplicationPlan plan)
        {
            var row = plan.Row;
            var added = new List<object>();
            try
            {
                var company = CompanyFor(row.Company, CompanyKind.Employer, added);
                if (company.Location is null && row.Location is not null && added.Contains(company))
                {
                    company.UpdateDetails(new CompanyDetails(Location: row.Location));
                }

                JobPosting? posting = null;
                if (row.Title is not null || row.Url is not null)
                {
                    posting = new JobPosting(company.Id, new JobPostingDetails(row.Title ?? UntitledPosting, row.Location, row.Remote), now);
                    posting.AddSighting(row.Source ?? ImportSource, row.Url, now);
                    added.Add(posting);
                }

                var (email, phone) = SplitContactInfo(row.ContactInfo);
                Contact? contactPerson = null;
                if (row.ContactPerson is not null)
                {
                    var (name, role) = SplitBracket(row.ContactPerson);
                    contactPerson = ContactFor(company, new ContactDetails(name, role, email, phone), added);
                }

                Contact? recruiter = null;
                if (row.Recruiter is not null)
                {
                    var (name, agencyName) = SplitBracket(row.Recruiter);
                    var info = contactPerson is null ? (email, phone) : (null, null);
                    recruiter = agencyName is null
                        ? ContactFor(company, new ContactDetails(name, RecruiterRole, info.email, info.phone), added)
                        : ContactFor(CompanyFor(agencyName, CompanyKind.Agency, added), new ContactDetails(name, null, info.email, info.phone), added);
                }

                var application = new JobApplication(company.Id, plan.Status!.Value, now, new ApplicationDetails(
                    posting?.Id,
                    row.Source,
                    recruiter?.Id,
                    contactPerson?.Id,
                    row.PostedSalary,
                    row.SalaryExpectation,
                    row.AppliedOn,
                    row.DocumentsSent,
                    row.Notes));
                application.SetInterest(row.Interest);
                added.Add(application);
                plan.Application = application;
                Commit(added);
            }
            catch (DomainException exception)
            {
                Rollback(added);
                plan.Action = ImportRowAction.Error;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.Invalid, null, exception.Message));
            }
        }

        public void BuildHistory(HistoryPlan plan)
        {
            var application = plan.Target?.Application;
            var row = plan.Row;
            if (application is null)
            {
                plan.Action = ImportRowAction.Error;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.NoApplication, "Firma", row.Company));
                return;
            }

            var type = plan.Type ?? HistoryEntryType.Other;
            if (application.History.Any(e => e.OccurredOn == row.Date && e.Type == type && e.Content == row.Content))
            {
                plan.Action = ImportRowAction.Skip;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.AlreadyImported));
                return;
            }

            try
            {
                var direction = type == HistoryEntryType.Application ? HistoryDirection.Outgoing
                    : type == HistoryEntryType.Note ? HistoryDirection.Internal
                    : HistoryDirection.Incoming;
                application.AddHistoryEntry(new HistoryEntryData(
                    row.Date!.Value, type, direction, Participant: row.Participant, Content: row.Content, Feedback: row.Feedback, NextStep: row.NextStep));
                HistoryEntries++;
            }
            catch (DomainException exception)
            {
                plan.Action = ImportRowAction.Error;
                row.Problems.Add(new ImportProblem(ImportProblemCodes.Invalid, null, exception.Message));
            }
        }

        /// <summary>The current next step comes from "Bewerbungen"; existing applications keep theirs.</summary>
        public void FinishNextSteps(List<ApplicationPlan> plans)
        {
            foreach (var plan in plans.Where(p => p.Action == ImportRowAction.Create && p.Application is not null))
            {
                plan.Application!.SetNextStep(plan.Row.NextStep, plan.Row.NextStepDue);
            }

            foreach (var (id, application) in _existingApplications)
            {
                var (step, due) = _existingNextSteps[id];
                application.SetNextStep(step, due);
            }
        }

        private Company CompanyFor(string name, CompanyKind kind, List<object> added)
        {
            var key = CompanyName.Normalize(name);
            if (existingCompanies.TryGetValue(key, out var existing))
            {
                return existing;
            }

            if (!_newCompanies.TryGetValue(key, out var company))
            {
                company = new Company(name, kind);
                _newCompanies[key] = company;
                added.Add(company);
            }

            return company;
        }

        private Contact ContactFor(Company company, ContactDetails details, List<object> added)
        {
            var key = (company.Id, details.Name.Trim().ToLowerInvariant());
            if (_contacts.TryGetValue(key, out var existing))
            {
                return existing;
            }

            var contact = new Contact(company.Id, details);
            _contacts[key] = contact;
            added.Add(contact);
            return contact;
        }

        private void Commit(List<object> added)
        {
            foreach (var entity in added)
            {
                switch (entity)
                {
                    case Company c: Companies.Add(c); break;
                    case Contact c: Contacts.Add(c); break;
                    case JobPosting p: Postings.Add(p); break;
                    case JobApplication a: Applications.Add(a); break;
                }
            }
        }

        private void Rollback(List<object> added)
        {
            foreach (var entity in added)
            {
                switch (entity)
                {
                    case Company c: _newCompanies.Remove(c.NormalizedName); break;
                    case Contact c: _contacts.Remove((c.CompanyId, c.Name.ToLowerInvariant())); break;
                }
            }
        }
    }
}
