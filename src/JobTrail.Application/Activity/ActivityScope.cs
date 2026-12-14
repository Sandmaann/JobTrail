using JobTrail.Domain.Activity;

namespace JobTrail.Application.Activity;

/// <summary>
/// Per request: while a scope is open, new records are logged with its action (e.g. "imported" instead of "created"),
/// or nothing is recorded automatically (<see cref="Suppress"/>).
/// </summary>
public sealed class ActivityScope
{
    /// <summary>Action for new records, or null for "created".</summary>
    public ActivityAction? CreatedAction { get; private set; }

    /// <summary>True while a service writes its own summary entry instead of one entry per changed record.</summary>
    public bool Suppressed { get; private set; }

    public IDisposable Suppress()
    {
        var previous = Suppressed;
        Suppressed = true;
        return new Restore(() => Suppressed = previous);
    }

    public IDisposable Begin(ActivityAction createdAction)
    {
        var previous = CreatedAction;
        CreatedAction = createdAction;
        return new Restore(() => CreatedAction = previous);
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
