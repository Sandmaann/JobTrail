using System.Net;
using System.Text.RegularExpressions;
using JobTrail.Application.Mail;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.Extensions.Options;

namespace JobTrail.Infrastructure.Mail;

/// <summary>The dedicated mailbox over IMAP with MailKit.</summary>
internal sealed partial class ImapMailbox(IOptions<MailOptions> options) : IMailbox
{
    private readonly MailOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    /// <summary>The configured address, else the user name when it is a mail address.</summary>
    public string? Address =>
        !string.IsNullOrWhiteSpace(_options.Address) ? _options.Address.Trim()
        : _options.User?.Trim() is { } user && user.Contains('@', StringComparison.Ordinal) ? user
        : null;

    public async Task<IMailboxSession> OpenAsync(CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            throw new MailboxException("No mailbox is configured.");
        }

        var client = new ImapClient { Timeout = _options.TimeoutSeconds * 1000 };
        try
        {
            var security = _options.Security == "StartTls" ? SecureSocketOptions.StartTls : SecureSocketOptions.SslOnConnect;
            await client.ConnectAsync(_options.Host!, _options.Port, security, cancellationToken);
            await client.AuthenticateAsync(_options.User!, _options.Password!, cancellationToken);
            var source = await client.GetFolderAsync(_options.SourceFolder, cancellationToken);
            var namespaces = client.PersonalNamespaces;
            var root = (namespaces.Count > 0 ? client.GetFolder(namespaces[0]) : client.Inbox)
                ?? throw new MailboxException("The mailbox has no folder to create the JobTrail folders in.");
            var processed = await EnsureFolderAsync(root, _options.ProcessedFolder, cancellationToken);
            var unrecognized = await EnsureFolderAsync(root, _options.UnrecognizedFolder, cancellationToken);
            await source.OpenAsync(FolderAccess.ReadWrite, cancellationToken);
            return new Session(client, source, processed, unrecognized);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            client.Dispose();
            throw new MailboxException($"The mailbox could not be opened ({e.GetType().Name}: {Describe(e)}).", e);
        }
    }

    /// <summary>The server's message without anything that could contain the password (MailKit never puts it there).</summary>
    private static string Describe(Exception e) => e switch
    {
        AuthenticationException => "login failed",
        _ => e.Message,
    };

    /// <summary>Splits a configured path ("JobTrail/Verarbeitet") into levels.</summary>
    internal static IReadOnlyList<string> PathLevels(string path) =>
        path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Finds or creates the folder below <paramref name="root"/> and subscribes every level, so mail clients that show
    /// only subscribed folders (Thunderbird) show it. A failed subscription does not stop the run.
    /// </summary>
    internal static async Task<IMailFolder> EnsureFolderAsync(IMailFolder root, string path, CancellationToken cancellationToken)
    {
        var folder = root;
        foreach (var level in PathLevels(path))
        {
            var subfolders = await folder.GetSubfoldersAsync(false, cancellationToken);
            var parent = folder;
            folder = subfolders.FirstOrDefault(f => f.Name == level)
                ?? await parent.CreateAsync(level, true, cancellationToken)
                ?? throw new MailboxException($"The folder {path} could not be created.");
            if (!folder.IsSubscribed)
            {
                try
                {
                    await folder.SubscribeAsync(cancellationToken);
                }
                catch (ImapCommandException)
                {
                    // the server refused; the folder still works, it is only hidden in some mail clients
                }
            }
        }

        return folder;
    }

    /// <summary>
    /// Plain text of a mail: the text part, or the HTML part reduced to text with links kept as "text (url)". The HTML part
    /// wins when only it has links, as in forwarded alerts whose text part lost them.
    /// </summary>
    internal static string ToText(string? text, string? html)
    {
        var htmlHasLinks = html is not null && Link().IsMatch(html);
        if (!string.IsNullOrWhiteSpace(text) && (!htmlHasLinks || WebLink().IsMatch(text)))
        {
            return text.Trim();
        }

        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var result = Invisible().Replace(html, " ");
        result = Link().Replace(result, m =>
        {
            var label = Tags().Replace(m.Groups["text"].Value, " ").Trim();
            var url = WebUtility.HtmlDecode(m.Groups["url"].Value);
            return label.Length == 0 ? $" {url} " : $" {label} ({url}) ";
        });
        result = Breaks().Replace(result, "\n");
        result = WebUtility.HtmlDecode(Tags().Replace(result, " "));
        var lines = result.Split('\n').Select(l => Spaces().Replace(l, " ").Trim()).Where(l => l.Length > 0);
        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"<(script|style|head)\b.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Invisible();

    [GeneratedRegex(@"<a\b[^>]*\bhref\s*=\s*[""'](?<url>https?://[^""']+)[""'][^>]*>(?<text>.*?)</a\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Link();

    [GeneratedRegex(@"https?://", RegexOptions.IgnoreCase)]
    private static partial Regex WebLink();

    [GeneratedRegex(@"<\s*(br|/p|/div|/tr|/li|/h[1-6]|/table)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Breaks();

    [GeneratedRegex(@"<[^>]*>", RegexOptions.Singleline)]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t\r\f\v ]+")]
    private static partial Regex Spaces();

    private sealed class Session(ImapClient client, IMailFolder source, IMailFolder processed, IMailFolder unrecognized) : IMailboxSession
    {
        public async Task<IReadOnlyList<MailSummary>> ListAsync(CancellationToken cancellationToken)
        {
            var uids = await source.SearchAsync(SearchQuery.All, cancellationToken);
            if (uids.Count == 0)
            {
                return [];
            }

            return await SummariesAsync(source, uids, cancellationToken);
        }

        public async Task<IReadOnlyList<MailSummary>> RestoreUnrecognizedAsync(CancellationToken cancellationToken)
        {
            // IMAP has one selected folder per connection: select the "not recognized" folder, then the source again
            try
            {
                await unrecognized.OpenAsync(FolderAccess.ReadWrite, cancellationToken);
                var uids = await unrecognized.SearchAsync(SearchQuery.All, cancellationToken);
                if (uids.Count == 0)
                {
                    return [];
                }

                var mails = await SummariesAsync(unrecognized, uids, cancellationToken);
                await unrecognized.MoveToAsync(uids, source, cancellationToken);
                return mails;
            }
            finally
            {
                await source.OpenAsync(FolderAccess.ReadWrite, cancellationToken);
            }
        }

        public async Task<MailContent> ReadAsync(MailSummary mail, CancellationToken cancellationToken)
        {
            var message = await source.GetMessageAsync(Uid(mail), cancellationToken);
            return new MailContent(mail, ToText(message.TextBody, message.HtmlBody), message.HtmlBody);
        }

        public Task MoveAsync(MailSummary mail, MailTarget target, CancellationToken cancellationToken) =>
            source.MoveToAsync(Uid(mail), target == MailTarget.Processed ? processed : unrecognized, cancellationToken);

        public async ValueTask DisposeAsync()
        {
            if (client.IsConnected)
            {
                await client.DisconnectAsync(true);
            }

            client.Dispose();
        }

        private static async Task<IReadOnlyList<MailSummary>> SummariesAsync(IMailFolder folder, IList<UniqueId> uids, CancellationToken cancellationToken)
        {
            var items = await folder.FetchAsync(uids, MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope, cancellationToken);
            return items
                .OrderBy(i => i.UniqueId.Id)
                .Select(i => new MailSummary(
                    i.UniqueId.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    i.Envelope?.MessageId,
                    i.Envelope?.From.Mailboxes.FirstOrDefault()?.Address,
                    i.Envelope?.Subject ?? string.Empty,
                    i.Envelope?.Date ?? DateTimeOffset.MinValue))
                .ToList();
        }

        private static UniqueId Uid(MailSummary mail) => new(uint.Parse(mail.Id, System.Globalization.CultureInfo.InvariantCulture));
    }
}
