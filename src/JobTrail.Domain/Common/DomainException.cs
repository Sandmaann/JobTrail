namespace JobTrail.Domain.Common;

/// <summary>A rule of the domain was violated. <see cref="Code"/> is stable and meant for API error responses.</summary>
public sealed class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
