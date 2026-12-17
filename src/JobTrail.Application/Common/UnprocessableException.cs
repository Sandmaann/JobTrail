namespace JobTrail.Application.Common;

/// <summary>The request is well-formed but its content cannot be processed, e.g. pasted text that is not a job posting.</summary>
public sealed class UnprocessableException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    /// <summary>Values for the message shown to the user, e.g. how many lines a text is too long.</summary>
    public IReadOnlyDictionary<string, object> Details { get; init; } = new Dictionary<string, object>();
}
