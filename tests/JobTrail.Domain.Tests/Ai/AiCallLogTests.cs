using JobTrail.Domain.Ai;
using JobTrail.Domain.Common;

namespace JobTrail.Domain.Tests.Ai;

public class AiCallLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Related_id_without_type_is_dropped()
    {
        var log = new AiCallLog(new AiCallData("capture", " ", Guid.CreateVersion7(), "Claude", "claude-haiku-5-5", "i", "x"), Now);

        Assert.Null(log.RelatedEntityType);
        Assert.Null(log.RelatedEntityId);
    }

    [Fact]
    public void Purpose_is_required() =>
        Assert.Throws<DomainException>(() => new AiCallLog(new AiCallData(" ", null, null, "Claude", "m", "i", "x"), Now));

    [Fact]
    public void Completing_without_error_code_succeeds_and_keeps_the_model_if_none_is_reported()
    {
        var log = new AiCallLog(new AiCallData("capture", null, null, "Claude", "claude-haiku-5-5", "i", "x"), Now);

        log.Complete(new AiCallOutcome(-5, "{}", InputTokens: 10, OutputTokens: 2));

        Assert.True(log.Succeeded);
        Assert.Equal(("claude-haiku-5-5", 0), (log.Model, log.DurationMs));
    }

    [Fact]
    public void Completing_with_error_code_fails()
    {
        var log = new AiCallLog(new AiCallData("capture", null, null, "Claude", "m", "i", "x"), Now);

        log.Complete(new AiCallOutcome(100, ErrorCode: "ai_timeout", ErrorMessage: "Too slow."));

        Assert.False(log.Succeeded);
        Assert.Equal(("ai_timeout", "Too slow."), (log.ErrorCode, log.ErrorMessage));
    }

    [Fact]
    public void Relate_to_links_the_entry_to_a_record()
    {
        var log = new AiCallLog(new AiCallData("capture", null, null, "Claude", "m", "i", "x"), Now);
        var postingId = Guid.CreateVersion7();

        log.RelateTo("JobPosting", postingId);

        Assert.Equal(("JobPosting", (Guid?)postingId), (log.RelatedEntityType, log.RelatedEntityId));
        Assert.Throws<DomainException>(() => log.RelateTo(" ", postingId));
    }
}
