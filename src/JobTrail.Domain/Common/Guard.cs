namespace JobTrail.Domain.Common;

internal static class Guard
{
    public static string Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new DomainException(DomainErrorCodes.Required, $"{field} is required.")
            : value.Trim();

    /// <summary>Trims the value; empty or whitespace becomes null.</summary>
    public static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static int? Range(int? value, int min, int max, string field) =>
        value is null || (value >= min && value <= max)
            ? value
            : throw new DomainException(DomainErrorCodes.OutOfRange, $"{field} must be between {min} and {max}.");

    public static int? NotNegative(int? value, string field) =>
        value is null or >= 0
            ? value
            : throw new DomainException(DomainErrorCodes.OutOfRange, $"{field} must not be negative.");

    /// <summary>Accepts only absolute http and https URLs, so stored links are safe to render.</summary>
    public static string? WebUrl(string? value, string field)
    {
        var trimmed = Optional(value);
        if (trimmed is null)
        {
            return null;
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? trimmed
            : throw new DomainException(DomainErrorCodes.InvalidUrl, $"{field} must be an http or https URL.");
    }
}
