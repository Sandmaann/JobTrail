using JobTrail.Infrastructure.Persistence;
using JobTrail.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace JobTrail.Api.Auth;

public static class AuthServiceCollectionExtensions
{
    public const string CookieName = "jobtrail.auth";

    public static IServiceCollection AddAuth(this IServiceCollection services)
    {
        services.AddIdentityCore<IdentityUser>(options =>
            {
                // Length over composition rules (NIST SP 800-63B).
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<JobTrailDbContext>()
            .AddSignInManager();

        // Requests with a bearer header are authenticated by API token, all others by the session cookie.
        services.AddAuthentication(ApiTokenDefaults.SelectorScheme)
            .AddPolicyScheme(ApiTokenDefaults.SelectorScheme, null, options => options.ForwardDefaultSelector = context =>
                ApiTokenAuthenticationHandler.HasBearerToken(context.Request) ? ApiTokenDefaults.Scheme : IdentityConstants.ApplicationScheme)
            .AddScheme<AuthenticationSchemeOptions, ApiTokenAuthenticationHandler>(ApiTokenDefaults.Scheme, null)
            .AddIdentityCookies();
        services.AddSingleton<FailedTokenAttempts>();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;

            // An API answers with status codes, not with redirects to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // Keys in the data volume, so sessions survive container restarts and image updates.
        services.AddDataProtection().SetApplicationName("JobTrail");
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
            new ConfigureOptions<KeyManagementOptions>(options =>
            {
                var keys = new DirectoryInfo(sp.GetRequiredService<DataDirectory>().Combine("keys"));
                options.XmlRepository = new FileSystemXmlRepository(keys, sp.GetRequiredService<ILoggerFactory>());
            }));

        // Secure by default: every endpoint needs a signed-in user (or a token with full scope) unless it opts out with
        // AllowAnonymous. Capture endpoints also accept capture tokens; token management needs the session cookie.
        var sessionOrFullToken = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => ApiTokenScopes.IsSessionOrFullToken(context.User))
            .Build();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(sessionOrFullToken)
            .SetDefaultPolicy(sessionOrFullToken)
            .AddPolicy(ApiTokenDefaults.CapturePolicy, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(ApiTokenDefaults.SessionPolicy, policy => policy
                .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme)
                .RequireAuthenticatedUser());

        services.AddSingleton<SetupLock>();

        return services;
    }
}

/// <summary>Serializes first-run setup so two parallel requests cannot create two users.</summary>
internal sealed class SetupLock : IDisposable
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);

    public void Dispose() => Semaphore.Dispose();
}
