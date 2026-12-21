using JobTrail.Application.Mail;

namespace JobTrail.Api.Tests.Mail;

/// <summary>An in-memory mailbox; moved mails leave the source folder.</summary>
internal sealed class FakeMailbox : IMailbox
{
    private readonly List<MailContent> _mails = [];

    /// <summary>Mails in the "not recognized" folder.</summary>
    public List<MailContent> Unrecognized { get; } = [];

    public bool Configured { get; set; } = true;

    public bool FailOpen { get; set; }

    public bool FailMoves { get; set; }

    public List<(string Id, MailTarget Target)> Moves { get; } = [];

    public int Restores { get; private set; }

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

            var moved = box._mails.Single(m => m.Summary.Id == mail.Id);
            box._mails.Remove(moved);
            if (target == MailTarget.Unrecognized)
            {
                box.Unrecognized.Add(moved);
            }

            box.Moves.Add((mail.Id, target));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<MailSummary>> RestoreUnrecognizedAsync(CancellationToken cancellationToken)
        {
            var restored = box.Unrecognized.ToList();
            box.Unrecognized.Clear();
            box._mails.AddRange(restored);
            box.Restores++;
            return Task.FromResult<IReadOnlyList<MailSummary>>(restored.Select(m => m.Summary).ToList());
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
