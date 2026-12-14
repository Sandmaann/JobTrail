namespace JobTrail.Domain.Common;

/// <summary>Stable error codes of <see cref="DomainException"/>.</summary>
public static class DomainErrorCodes
{
    public const string Required = "required";
    public const string OutOfRange = "out_of_range";
    public const string InvalidUrl = "invalid_url";
    public const string InvalidStatusTransition = "invalid_status_transition";
    public const string UnknownHistoryEntry = "unknown_history_entry";
    public const string InvalidReference = "invalid_reference";
    public const string InvalidValue = "invalid_value";
}
