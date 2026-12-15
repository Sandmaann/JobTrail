using JobTrail.Domain.Common;

namespace JobTrail.Domain.Postings;

/// <summary>
/// An AI estimate of the yearly gross salary in euros for a posting, with the reasoning and the pages it is based on.
/// </summary>
public sealed record SalaryEstimate
{
    public const int MaxSalary = 1_000_000;
    public const int MaxSources = 10;

    public SalaryEstimate(int min, int max, string? reasoning, IReadOnlyList<string> sources, DateTimeOffset estimatedAt)
    {
        Min = Guard.Range(min, 0, MaxSalary, "Minimum salary")!.Value;
        Max = Guard.Range(max, 0, MaxSalary, "Maximum salary")!.Value;
        if (Min > Max)
        {
            throw new DomainException(DomainErrorCodes.OutOfRange, "The minimum salary must not exceed the maximum.");
        }

        Reasoning = Guard.Optional(reasoning);
        Sources = [.. (sources ?? []).Select(s => s?.Trim()).OfType<string>().Where(s => s.Length > 0).Distinct().Take(MaxSources)];
        EstimatedAt = estimatedAt;
    }

    public int Min { get; }

    public int Max { get; }

    public string? Reasoning { get; }

    public IReadOnlyList<string> Sources { get; }

    public DateTimeOffset EstimatedAt { get; }
}
