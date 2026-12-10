using System.Security.Claims;
using JobTrail.Application.Activity;
using JobTrail.Domain.Activity;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JobTrail.Api.Auth;

/// <summary>First-run setup and cookie login for the single user. There is deliberately no registration endpoint.</summary>
public static partial class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var setup = app.MapGroup("/api/setup").WithTags("Setup").AllowAnonymous();
        setup.MapGet("/status", GetSetupStatusAsync).WithName("GetSetupStatus");
        setup.MapPost("/", CompleteSetupAsync).WithName("CompleteSetup").ProducesProblem(StatusCodes.Status409Conflict);

        var auth = app.MapGroup("/api/auth").WithTags("Auth");
        auth.MapPost("/login", LoginAsync).WithName("Login").ProducesProblem(StatusCodes.Status401Unauthorized).AllowAnonymous();
        auth.MapPost("/logout", LogoutAsync).WithName("Logout").AllowAnonymous();
        auth.MapGet("/me", GetCurrentUserAsync).WithName("GetCurrentUser");

        return app;
    }

    internal static async Task<Ok<SetupStatusResponse>> GetSetupStatusAsync(UserManager<IdentityUser> users, CancellationToken cancellationToken) =>
        TypedResults.Ok(new SetupStatusResponse(SetupRequired: !await users.Users.AnyAsync(cancellationToken)));

    internal static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> CompleteSetupAsync(
        SetupRequest request,
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        SetupLock setupLock,
        ILogger<AuthLog> logger,
        CancellationToken cancellationToken)
    {
        await setupLock.Semaphore.WaitAsync(cancellationToken);
        try
        {
            if (await users.Users.AnyAsync(cancellationToken))
            {
                return Problem(StatusCodes.Status409Conflict, "Setup has already been completed.", AuthErrorCodes.SetupCompleted);
            }

            var email = request.Email.Trim();
            var user = new IdentityUser { UserName = email, Email = email };
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded)
            {
                return TypedResults.ValidationProblem(result.Errors
                    .GroupBy(e => e.Code.Contains("Password", StringComparison.Ordinal) ? "password" : "email")
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Code).ToArray()));
            }

            LogInitialUserCreated(logger);
            await signIn.SignInAsync(user, isPersistent: false);
            return TypedResults.NoContent();
        }
        finally
        {
            setupLock.Semaphore.Release();
        }
    }

    internal static async Task<Results<NoContent, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        IActivityService activity,
        ILogger<AuthLog> logger,
        CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            LogLoginFailed(logger);
            await activity.RecordAccountAsync(ActivityAction.LoginFailed, cancellationToken);
            return InvalidCredentials();
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password, request.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await activity.RecordAccountAsync(ActivityAction.LoggedIn, cancellationToken);
            return TypedResults.NoContent();
        }

        await activity.RecordAccountAsync(ActivityAction.LoginFailed, cancellationToken);

        if (result.IsLockedOut)
        {
            LogLockedOut(logger);
            return Problem(StatusCodes.Status401Unauthorized, "Too many failed attempts. Try again later.", AuthErrorCodes.LockedOut);
        }

        LogLoginFailed(logger);
        return InvalidCredentials();
    }

    internal static async Task<NoContent> LogoutAsync(SignInManager<IdentityUser> signIn)
    {
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    internal static async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        UserManager<IdentityUser> users)
    {
        var user = await users.GetUserAsync(principal);
        return user?.Email is { } email
            ? TypedResults.Ok(new CurrentUserResponse(email))
            : TypedResults.Unauthorized();
    }

    private static ProblemHttpResult InvalidCredentials() =>
        Problem(StatusCodes.Status401Unauthorized, "Email or password is incorrect.", AuthErrorCodes.InvalidCredentials);

    private static ProblemHttpResult Problem(int status, string detail, string code) =>
        TypedResults.Problem(detail: detail, statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    [LoggerMessage(Level = LogLevel.Information, Message = "Initial user created")]
    private static partial void LogInitialUserCreated(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Login failed")]
    private static partial void LogLoginFailed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Login rejected: user is locked out")]
    private static partial void LogLockedOut(ILogger logger);
}

/// <summary>Log category for authentication events. Never log email addresses or passwords.</summary>
public sealed class AuthLog;
