using System.ComponentModel.DataAnnotations;
using JobTrail.Domain.Budgets;

namespace JobTrail.Application.Budgets;

/// <summary>Daily limits of background AI calls per kind (section <c>AiBudgets</c>); 0 turns a kind off unless raised for a day.</summary>
public sealed class AiBudgetOptions
{
    public const string SectionName = "AiBudgets";

    /// <summary>Scoring calls per day, one per posting.</summary>
    [Range(0, AiBudgetDay.MaxLimit)]
    public int Scoring { get; set; } = 50;

    /// <summary>Alert mails read by the AI per day, one call per mail.</summary>
    [Range(0, AiBudgetDay.MaxLimit)]
    public int MailExtraction { get; set; } = 20;

    /// <summary>Web researches per day, one per posting.</summary>
    [Range(0, AiBudgetDay.MaxLimit)]
    public int Research { get; set; } = 20;

    public int DailyLimit(AiBudgetKind kind) => kind switch
    {
        AiBudgetKind.Scoring => Scoring,
        AiBudgetKind.MailExtraction => MailExtraction,
        AiBudgetKind.Research => Research,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
