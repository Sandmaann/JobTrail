namespace JobTrail.Application.Common;

/// <summary>The request is well-formed but its content cannot be processed, e.g. pasted text that is not a job posting.</summary>
public sealed class UnprocessableException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
