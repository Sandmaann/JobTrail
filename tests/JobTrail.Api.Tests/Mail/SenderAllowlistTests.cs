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
        Assert.True(SenderAllowlist.IsAllowed("me@example.org", text, Allowed, []));
    }

    [Fact]
    public void A_sender_mentioned_in_the_body_text_does_not_count()
    {
        Assert.False(SenderAllowlist.IsAllowed("me@example.org", "Schreib an alerts@stepstone.de, wenn du Fragen hast.", Allowed, []));
    }

    [Theory]
    [InlineData("alerts_at_mail_stepstone_de_k3x9q@passmail.net", true)]
    [InlineData("Alerts_At_StepStone_DE_k3x9q@PassMail.net", true)]
    [InlineData("jobs_at_example_com_abcde@passinbox.com", true)]
    [InlineData("alerts_at_stepstone_de@passmail.net", true)]
    [InlineData("other_at_example_com_abcde@passmail.net", false)]
    [InlineData("alerts_at_stepstone_de_k3x9q@other.example", false)]
    [InlineData("alerts_at_evil_example_k3x9q@passmail.net", false)]
    [InlineData("alerts_at_k3x9q@passmail.net", false)]
    public void Reverse_aliases_count_by_their_original_sender(string sender, bool allowed)
    {
        Assert.Equal(allowed, SenderAllowlist.Matches(sender, Allowed, MailSettings.DefaultAliasDomains));
    }

    [Fact]
    public void Reverse_aliases_of_austrian_domains_are_read()
    {
        Assert.Contains("jobs@karriere.at", SenderAllowlist.AliasOriginals("jobs_at_karriere_at_abcde@passmail.net", ["passmail.net"]));
    }

    [Fact]
    public void Without_alias_domains_reverse_aliases_are_not_read()
    {
        Assert.False(SenderAllowlist.Matches("alerts_at_stepstone_de_k3x9q@passmail.net", Allowed, []));
    }

    [Fact]
    public void Forwarded_reverse_aliases_count_by_their_original_sender()
    {
        const string text = "-------- Weitergeleitete Nachricht --------\nVon: StepStone - alerts at stepstone.de <alerts_at_stepstone_de_k3x9q@passmail.net>";

        Assert.True(SenderAllowlist.IsAllowed("me@example.org", text, Allowed, MailSettings.DefaultAliasDomains));
    }

    [Fact]
    public void Alias_domains_must_be_domains()
    {
        Assert.Equal(DomainErrorCodes.InvalidValue,
            Assert.Throws<DomainException>(() => new MailSettings(["stepstone.de"], ["me@passmail.net"])).Code);
        Assert.Equal(["passmail.net"], new MailSettings(["stepstone.de"], [" @PassMail.net "]).AliasDomains);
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
