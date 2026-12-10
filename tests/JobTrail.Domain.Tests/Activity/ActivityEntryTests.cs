using JobTrail.Domain.Activity;

namespace JobTrail.Domain.Tests.Activity;

public class ActivityEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Long_names_and_values_are_cut()
    {
        var entry = new ActivityEntry(Now, ActivityAction.Changed, ActivityArea.Posting, "JobPosting", Guid.CreateVersion7(), new string('n', 600),
            changes: [new ActivityChange("Description", new string('a', 501), "short")]);

        Assert.Equal(ActivityEntry.MaxValueLength, entry.DisplayName!.Length);
        Assert.Equal(ActivityEntry.MaxValueLength, entry.Changes[0].OldValue!.Length);
        Assert.EndsWith("…", entry.Changes[0].OldValue);
        Assert.Equal("short", entry.Changes[0].NewValue);
    }

    [Fact]
    public void Entity_id_needs_an_entity_type()
    {
        var entry = new ActivityEntry(Now, ActivityAction.LoggedIn, ActivityArea.Account, " ", Guid.CreateVersion7());

        Assert.Equal((null, (Guid?)null), (entry.EntityType, entry.EntityId));
        Assert.Empty(entry.Changes);
    }
}
