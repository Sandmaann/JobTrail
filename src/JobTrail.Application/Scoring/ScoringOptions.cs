using System.ComponentModel.DataAnnotations;
using JobTrail.Domain.Scoring;

namespace JobTrail.Application.Scoring;

/// <summary>Settings of the AI scoring of new postings (section <c>Scoring</c>).</summary>
public sealed class ScoringOptions
{
    public const string SectionName = "Scoring";

    /// <summary>Most scoring calls per local day; 0 turns scoring off unless raised for a day by hand.</summary>
    [Range(0, ScoringDay.MaxLimit)]
    public int DailyLimit { get; set; } = 50;
}
