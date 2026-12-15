using JobTrail.Domain.Applications;
using JobTrail.Domain.Common;

namespace JobTrail.Domain.Tests.Applications;

public class CoverLetterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_too_long_letter_is_rejected_and_the_old_one_kept()
    {
        var application = new JobApplication(Guid.NewGuid(), ApplicationStatus.Preparing, Now);
        application.SetCoverLetter("Alt", Now);

        var e = Assert.Throws<DomainException>(() =>
            application.SetCoverLetter(new string('x', JobApplication.MaxCoverLetterLength + 1), Now.AddHours(1)));

        Assert.Equal(DomainErrorCodes.OutOfRange, e.Code);
        Assert.Equal(("Alt", (DateTimeOffset?)Now), (application.CoverLetter, application.CoverLetterUpdatedAt));
    }
}
