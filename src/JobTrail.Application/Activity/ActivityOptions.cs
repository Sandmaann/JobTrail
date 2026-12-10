using System.ComponentModel.DataAnnotations;

namespace JobTrail.Application.Activity;

/// <summary>Settings of the activity history (section <c>Activity</c>).</summary>
public sealed class ActivityOptions
{
    public const string SectionName = "Activity";

    /// <summary>Activity entries older than this are deleted.</summary>
    [Range(1, 3650)]
    public int RetentionDays { get; set; } = 365;
}
