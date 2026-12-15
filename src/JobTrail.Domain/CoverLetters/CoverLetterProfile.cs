using JobTrail.Domain.Common;

namespace JobTrail.Domain.CoverLetters;

public sealed record CoverLetterProfileDetails(string? Cv, string? Guidance, string? SampleLetter);

/// <summary>
/// What the AI writes cover letters from: the CV as text, guidance on style and content, and an optional sample letter.
/// There is one per installation.
/// </summary>
public sealed class CoverLetterProfile : Entity
{
    public const int MaxCvLength = 20000;
    public const int MaxGuidanceLength = 5000;
    public const int MaxSampleLetterLength = 10000;

    public CoverLetterProfile(CoverLetterProfileDetails details) => Update(details);

    private CoverLetterProfile()
    {
    }

    /// <summary>The CV as plain text.</summary>
    public string? Cv { get; private set; }

    /// <summary>Salutation, length, tone, what to mention or avoid.</summary>
    public string? Guidance { get; private set; }

    /// <summary>A letter written before, as an example of style and structure.</summary>
    public string? SampleLetter { get; private set; }

    public CoverLetterProfileDetails Details => new(Cv, Guidance, SampleLetter);

    public void Update(CoverLetterProfileDetails details)
    {
        // all checked before anything changes
        var cv = Text(details.Cv, MaxCvLength, "CV");
        var guidance = Text(details.Guidance, MaxGuidanceLength, "Guidance");
        var sampleLetter = Text(details.SampleLetter, MaxSampleLetterLength, "Sample letter");
        Cv = cv;
        Guidance = guidance;
        SampleLetter = sampleLetter;
    }

    private static string? Text(string? value, int maxLength, string field)
    {
        var text = Guard.Optional(value);
        return text is { Length: var length } && length > maxLength
            ? throw new DomainException(DomainErrorCodes.OutOfRange, $"{field} must be at most {maxLength} characters.")
            : text;
    }
}
