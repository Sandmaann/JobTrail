namespace JobTrail.Api.Auth;

public sealed record SetupStatusResponse(bool SetupRequired);

public sealed record SetupRequest(string Email, string Password);

public sealed record LoginRequest(string Email, string Password, bool RememberMe);

public sealed record CurrentUserResponse(string Email);

/// <summary>Machine-readable error codes in ProblemDetails (<c>code</c> extension); the web app maps them to texts.</summary>
public static class AuthErrorCodes
{
    public const string InvalidCredentials = "invalid_credentials";
    public const string LockedOut = "locked_out";
    public const string SetupCompleted = "setup_completed";
}
