using JobTrail.Application.Mail;
using JobTrail.Domain.Common;
using JobTrail.Domain.Mail;

namespace JobTrail.Api.Tests.Mail;

public class SenderAllowlistTests
{
    private static readonly IReadOnlyList<string> Allowed = ["stepstone.de", "jobs@example.com"];

    [Theory]
    [InlineData("alerts@stepstone.de", true)]
    [InlineData("Alerts@Mail.StepStone.DE", true)]
    [InlineData("jobs@example.com", true)]
    [InlineData("other@example.com", false)]
    [InlineData("alerts@notstepstone.de", false)]
    [InlineData("stepstone.de@evil.example", false)]
    [InlineData(null, false)]
    public void Senders_match_addresses_and_domains_with_subdomains(string? sender, bool allowed)
    {
        Assert.Equal(allowed, SenderAllowlist.Matches(sender, Allowed));
    }

    [Theory]
    [InlineData("---------- Forwarded message ---------\nFrom: StepStone <alerts@stepstone.de>\nDate: …")]
    [InlineData("-------- Weitergeleitete Nachricht --------\nVon: jobs@example.com\nBetreff: Jobs")]
    [InlineData("> **Von:** \"StepStone\" <alerts@stepstone.de>")]
    public void Forwarded_mails_count_by_the_original_sender(string text)
    {
        Assert.True(SenderAllowlist.IsAllowed("me@example.org", text, Allowed));
    }

    [Fact]
    public void A_sender_mentioned_in_the_body_text_does_not_count()
    {
        Assert.False(SenderAllowlist.IsAllowed("me@example.org", "Schreib an alerts@stepstone.de, wenn du Fragen hast.", Allowed));
    }

    [Fact]
    public void Allowlist_entries_are_normalized()
    {
        Assert.Equal(["stepstone.de", "jobs@example.com", "indeed.com"],
            MailSettings.Normalize([" StepStone.de ", "@stepstone.de", "jobs@Example.com", "*.indeed.com", ""]));
    }

    [Theory]
    [InlineData("stepstone")]
    [InlineData("a@b@c.de")]
    [InlineData("step stone.de")]
    [InlineData(".de")]
    public void Invalid_entries_are_rejected(string entry)
    {
        Assert.Equal(DomainErrorCodes.InvalidValue, Assert.Throws<DomainException>(() => MailSettings.Normalize([entry])).Code);
    }
}
