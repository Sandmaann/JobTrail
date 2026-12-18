using JobTrail.Application.Mail;
using JobTrail.Infrastructure.Mail;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Tests.Mail;

/// <summary>The parts of the IMAP mailbox that work without a server.</summary>
public sealed class ImapMailboxTests
{
    [Theory]
    [InlineData(null, "user", "secret")]
    [InlineData("imap.example.com", " ", "secret")]
    [InlineData("imap.example.com", "user", null)]
    public async Task Mailbox_is_off_without_host_user_and_password(string? host, string? user, string? password)
    {
        var mailbox = new ImapMailbox(Options.Create(new MailOptions { Host = host, User = user, Password = password }));

        Assert.False(mailbox.IsConfigured);
        await Assert.ThrowsAsync<MailboxException>(() => mailbox.OpenAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("alerts@example.com", null, "alerts@example.com")]
    [InlineData("x7k2-user", null, null)]
    [InlineData("x7k2-user", " q9z.alerts@example.com ", "q9z.alerts@example.com")]
    [InlineData("alerts@example.com", "other@example.com", "other@example.com")]
    public void Address_is_the_configured_address_or_the_user_name_if_it_is_one(string user, string? address, string? expected)
    {
        var options = new MailOptions { Host = "imap.example.com", User = user, Address = address, Password = "secret" };

        Assert.Equal(expected, new ImapMailbox(Options.Create(options)).Address);
    }

    [Fact]
    public void Mailbox_is_on_with_host_user_and_password()
    {
        var options = new MailOptions { Host = "imap.example.com", User = "alerts@example.com", Password = "secret" };

        Assert.True(new ImapMailbox(Options.Create(options)).IsConfigured);
    }

    [Theory]
    [InlineData("JobTrail/Verarbeitet", new[] { "JobTrail", "Verarbeitet" })]
    [InlineData(" JobTrail / Nicht erkannt/ ", new[] { "JobTrail", "Nicht erkannt" })]
    [InlineData("Archiv", new[] { "Archiv" })]
    public void Folder_paths_are_split_into_levels(string path, string[] levels)
    {
        Assert.Equal(levels, ImapMailbox.PathLevels(path));
    }

    [Fact]
    public async Task New_folders_are_created_and_subscribed()
    {
        var root = FakeMailFolder.Create("");

        var folder = await ImapMailbox.EnsureFolderAsync(root.Folder, "JobTrail/Verarbeitet", TestContext.Current.CancellationToken);

        var parent = root.Child("JobTrail");
        Assert.Equal("Verarbeitet", folder.Name);
        Assert.True(parent.Subscribed);
        Assert.True(parent.Child("Verarbeitet").Subscribed);
    }

    [Fact]
    public async Task Existing_unsubscribed_folders_get_subscribed()
    {
        var root = FakeMailFolder.Create("");
        var existing = root.Add("JobTrail").Add("Nicht erkannt");

        await ImapMailbox.EnsureFolderAsync(root.Folder, "JobTrail/Nicht erkannt", TestContext.Current.CancellationToken);

        Assert.True(root.Child("JobTrail").Subscribed);
        Assert.True(existing.Subscribed);
        Assert.Single(root.Child("JobTrail").Children);
    }

    [Fact]
    public async Task A_refused_subscription_does_not_stop_the_setup()
    {
        var root = FakeMailFolder.Create("");
        root.RefuseSubscribe = true;

        var folder = await ImapMailbox.EnsureFolderAsync(root.Folder, "JobTrail/Verarbeitet", TestContext.Current.CancellationToken);

        Assert.Equal("Verarbeitet", folder.Name);
        Assert.False(root.Child("JobTrail").Subscribed);
    }

    [Fact]
    public void Text_part_is_used_when_there_is_one()
    {
        Assert.Equal("Neue Jobs für dich", ImapMailbox.ToText("  Neue Jobs für dich \n", "<p>ignored</p>"));
    }

    [Fact]
    public void Text_part_with_links_is_used_even_when_the_html_has_links()
    {
        Assert.Equal(
            "Backend Developer: https://jobs.example.com/1",
            ImapMailbox.ToText("Backend Developer: https://jobs.example.com/1", """<a href="https://jobs.example.com/1">Backend Developer</a>"""));
    }

    [Fact]
    public void Html_is_used_when_only_it_has_the_links()
    {
        // forwarded alerts: the text part lost the links, the HTML part still has them
        const string text = "> Backend Developer (m/w/d)\n> Muster GmbH\n> Example City";
        const string html = """
            <blockquote><a href="https://www.portal.example.com/m/abc123"><b>Backend Developer (m/w/d)</b></a><br>
            Muster GmbH<br>Example City</blockquote>
            """;

        Assert.Equal(
            "Backend Developer (m/w/d) (https://www.portal.example.com/m/abc123)\nMuster GmbH\nExample City",
            ImapMailbox.ToText(text, html));
    }

    [Fact]
    public void Html_is_reduced_to_text_with_links_kept()
    {
        const string html = """
            <html><head><style>p { color: red; }</style></head><body>
            <h1>3 neue Jobs</h1>
            <table><tr><td><a href="https://jobs.example.com/view?id=1&amp;src=mail"><b>Backend Developer</b></a></td></tr>
            <tr><td>Muster GmbH &ndash; Example City</td></tr></table>
            <p>Abmelden: <a href="https://jobs.example.com/unsubscribe"></a></p>
            <script>track();</script>
            </body></html>
            """;

        var text = ImapMailbox.ToText(null, html);

        Assert.Equal(
            "3 neue Jobs\nBackend Developer (https://jobs.example.com/view?id=1&src=mail)\nMuster GmbH – Example City\nAbmelden: https://jobs.example.com/unsubscribe",
            text);
    }

    [Fact]
    public void Empty_mail_has_empty_text()
    {
        Assert.Equal(string.Empty, ImapMailbox.ToText(null, null));
    }
}
