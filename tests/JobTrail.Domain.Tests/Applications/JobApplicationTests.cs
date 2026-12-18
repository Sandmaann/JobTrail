using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;

namespace JobTrail.Domain.Tests.Applications;

public class JobApplicationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid CompanyId = Guid.NewGuid();

    private static JobApplication NewApplication(ApplicationStatus status = ApplicationStatus.Applied) =>
        new(CompanyId, status, Now);

    [Theory]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.Applied)]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Interview)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Offer)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Offer)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.TechnicalInterview)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.FurtherInterview)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.TechnicalInterview)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.FurtherInterview)]
    [InlineData(ApplicationStatus.TechnicalInterview, ApplicationStatus.FurtherInterview)]
    [InlineData(ApplicationStatus.TechnicalInterview, ApplicationStatus.Offer)]
    [InlineData(ApplicationStatus.TechnicalInterview, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.TechnicalInterview, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.FurtherInterview, ApplicationStatus.Offer)]
    [InlineData(ApplicationStatus.FurtherInterview, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.FurtherInterview, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Offer, ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Offer, ApplicationStatus.Rejected)]
    public void Allowed_status_transitions_succeed(ApplicationStatus from, ApplicationStatus to)
    {
        var application = NewApplication(from);

        application.ChangeStatus(to);

        Assert.Equal(to, application.Status);
    }

    [Theory]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.Interview)]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.Offer)]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.Rejected)]
    [InlineData(ApplicationStatus.Applied, ApplicationStatus.Preparing)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Applied)]
    [InlineData(ApplicationStatus.Offer, ApplicationStatus.Interview)]
    [InlineData(ApplicationStatus.Preparing, ApplicationStatus.TechnicalInterview)]
    [InlineData(ApplicationStatus.TechnicalInterview, ApplicationStatus.Interview)]
    [InlineData(ApplicationStatus.FurtherInterview, ApplicationStatus.TechnicalInterview)]
    [InlineData(ApplicationStatus.FurtherInterview, ApplicationStatus.Applied)]
    [InlineData(ApplicationStatus.Offer, ApplicationStatus.FurtherInterview)]
    [InlineData(ApplicationStatus.Rejected, ApplicationStatus.Applied)]
    [InlineData(ApplicationStatus.Withdrawn, ApplicationStatus.Applied)]
    public void Invalid_status_transitions_are_rejected(ApplicationStatus from, ApplicationStatus to)
    {
        var application = NewApplication(from);

        var error = Assert.Throws<DomainException>(() => application.ChangeStatus(to));

        Assert.Equal(DomainErrorCodes.InvalidStatusTransition, error.Code);
        Assert.Equal(from, application.Status);
    }

    [Fact]
    public void Changing_to_the_same_status_is_allowed()
    {
        var application = NewApplication(ApplicationStatus.Interview);

        application.ChangeStatus(ApplicationStatus.Interview);

        Assert.Equal(ApplicationStatus.Interview, application.Status);
    }

    [Fact]
    public void History_entry_with_next_step_updates_the_current_next_step()
    {
        var application = NewApplication();
        application.SetNextStep("Send CV", new DateOnly(2026, 12, 12));

        var entry = application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 11), HistoryEntryType.Call, HistoryDirection.Incoming,
            Content: "Recruiter called about the role.", NextStep: "Prepare interview", NextStepDue: new DateOnly(2026, 12, 18)));

        Assert.Equal("Prepare interview", application.NextStep);
        Assert.Equal(new DateOnly(2026, 12, 18), application.NextStepDue);
        Assert.Equal("Prepare interview", entry.NextStep);
        Assert.Equal(new DateOnly(2026, 12, 18), entry.NextStepDue);
    }

    [Fact]
    public void History_entry_without_next_step_keeps_the_current_next_step()
    {
        var application = NewApplication();
        application.SetNextStep("Wait for feedback", new DateOnly(2026, 12, 24));

        application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 11), HistoryEntryType.Note, HistoryDirection.Internal, Content: "Read the company blog."));

        Assert.Equal("Wait for feedback", application.NextStep);
        Assert.Equal(new DateOnly(2026, 12, 24), application.NextStepDue);
    }

    [Fact]
    public void Last_contact_is_the_latest_non_internal_history_entry()
    {
        var application = NewApplication();
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 1), HistoryEntryType.Application, HistoryDirection.Outgoing));
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 5), HistoryEntryType.Mail, HistoryDirection.Incoming));
        application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 8), HistoryEntryType.Note, HistoryDirection.Internal));

        Assert.Equal(new DateOnly(2026, 12, 5), application.LastContactOn);
    }

    [Fact]
    public void Last_contact_is_empty_without_history()
    {
        Assert.Null(NewApplication().LastContactOn);
    }

    [Fact]
    public void Reply_must_reference_an_entry_of_the_same_application()
    {
        var application = NewApplication();

        var error = Assert.Throws<DomainException>(() => application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 11), HistoryEntryType.Mail, HistoryDirection.Outgoing, InReplyToId: Guid.NewGuid())));

        Assert.Equal(DomainErrorCodes.UnknownHistoryEntry, error.Code);
    }

    [Fact]
    public void Reply_to_an_existing_entry_is_linked()
    {
        var application = NewApplication();
        var incoming = application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 5), HistoryEntryType.Mail, HistoryDirection.Incoming));

        var reply = application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 6), HistoryEntryType.Mail, HistoryDirection.Outgoing, InReplyToId: incoming.Id));

        Assert.Equal(incoming.Id, reply.InReplyToId);
    }

    [Fact]
    public void Removing_an_entry_clears_replies_to_it()
    {
        var application = NewApplication();
        var incoming = application.AddHistoryEntry(new HistoryEntryData(new DateOnly(2026, 12, 5), HistoryEntryType.Mail, HistoryDirection.Incoming));
        var reply = application.AddHistoryEntry(new HistoryEntryData(
            new DateOnly(2026, 12, 6), HistoryEntryType.Mail, HistoryDirection.Outgoing, InReplyToId: incoming.Id));

        application.RemoveHistoryEntry(incoming.Id);

        Assert.DoesNotContain(application.History, e => e.Id == incoming.Id);
        Assert.Null(reply.InReplyToId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Interest_must_be_between_one_and_five(int interest)
    {
        var application = NewApplication();

        var error = Assert.Throws<DomainException>(() => application.SetInterest(interest));

        Assert.Equal(DomainErrorCodes.OutOfRange, error.Code);
    }

    [Fact]
    public void Negative_salary_is_rejected()
    {
        var application = NewApplication();

        Assert.Throws<DomainException>(() => application.UpdateDetails(application.Details with { PostedSalary = -1 }));
    }

    [Fact]
    public void Archive_and_restore()
    {
        var application = NewApplication();

        application.Archive(Now);
        Assert.True(application.IsArchived);
        Assert.Equal(Now, application.ArchivedAt);

        application.Restore();
        Assert.False(application.IsArchived);
        Assert.Null(application.ArchivedAt);
    }

    [Fact]
    public void Archiving_twice_keeps_the_first_date()
    {
        var application = NewApplication();
        application.Archive(Now);

        application.Archive(Now.AddDays(1));

        Assert.Equal(Now, application.ArchivedAt);
    }
}
