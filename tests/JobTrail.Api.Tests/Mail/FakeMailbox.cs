using JobTrail.Application.Mail;

namespace JobTrail.Api.Tests.Mail;

/// <summary>An in-memory mailbox; moved mails leave the source folder.</summary>
internal sealed class FakeMailbox : IMailbox
{
    private readonly List<MailContent> _mails = [];

    public bool Configured { get; set; } = true;

    public bool FailOpen { get; set; }

    public bool FailMoves { get; set; }

    public List<(string Id, MailTarget Target)> Moves { get; } = [];

    public bool IsConfigured => Configured;

    public string? Address { get; set; } = "alerts@mail.example.com";

    public void Add(string id, string from, string subject, string? text = null, string? messageId = null) =>
        _mails.Add(new MailContent(
            new MailSummary(id, messageId ?? $"<{id}@mail.example.com>", from, subject, new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero)),
            text ?? $"{subject}\nBackend Developer – Muster GmbH – Example City",
            null));

    public Task<IMailboxSession> OpenAsync(CancellationToken cancellationToken) =>
        FailOpen ? throw new MailboxException("Login failed.") : Task.FromResult<IMailboxSession>(new Session(this));

    private sealed class Session(FakeMailbox box) : IMailboxSession
    {
        public Task<IReadOnlyList<MailSummary>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MailSummary>>(box._mails.Select(m => m.Summary).ToList());

        public Task<MailContent> ReadAsync(MailSummary mail, CancellationToken cancellationToken) =>
            Task.FromResult(box._mails.Single(m => m.Summary.Id == mail.Id));

        public Task MoveAsync(MailSummary mail, MailTarget target, CancellationToken cancellationToken)
        {
            if (box.FailMoves)
            {
                throw new MailboxException("Moving failed.");
            }

            box._mails.RemoveAll(m => m.Summary.Id == mail.Id);
            box.Moves.Add((mail.Id, target));
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
