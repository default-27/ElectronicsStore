using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OnlineShop.Modules.Accounts.Application;
using OnlineShop.Modules.Accounts.Application.Authentication;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Presentation.Security;

/// <summary>
/// Approved credential transport: cookies. A short-lived access cookie (30 minutes, never sliding)
/// carries UserId, user_session_id and database roles; a separate HttpOnly device-session cookie,
/// sent only to /api/accounts/refresh, carries the long-lived session id and secret.
/// </summary>
public static class AccountsAuthentication
{
    public const string Scheme = "Accounts";
    public const string UserIdClaim = "sub";
    public const string SessionIdClaim = "user_session_id";
    public const string AccessCookieName = "os_access";
    public const string SessionCookieName = "os_session";
    public const string CsrfCookieName = "os_csrf";
    public const string CsrfHeaderName = "X-CSRF-TOKEN";
    public const string RefreshPath = "/api/accounts/refresh";
    public const string CustomerPolicy = "Customer";
    public const string AdminPolicy = "Admin";

    public static IServiceCollection AddAccountsPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddAuthentication(Scheme)
            .AddCookie(Scheme, options =>
            {
                options.Cookie.Name = AccessCookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.Path = "/";
                options.SlidingExpiration = false;
                options.Events = new CookieAuthenticationEvents
                {
                    OnRedirectToLogin = context => WriteStatus(context.Response, StatusCodes.Status401Unauthorized),
                    OnRedirectToAccessDenied = context => WriteStatus(context.Response, StatusCodes.Status403Forbidden),
                    OnValidatePrincipal = ValidatePrincipalAsync,
                };
            });
        services
            .AddOptions<CookieAuthenticationOptions>(Scheme)
            .Configure<IOptions<AccountsOptions>>((cookie, accounts) => cookie.ExpireTimeSpan = accounts.Value.AccessSessionLifetime);

        services.AddAuthorizationBuilder()
            .AddPolicy(CustomerPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(Role.CustomerCode))
            .AddPolicy(AdminPolicy, policy => policy.RequireAuthenticatedUser().RequireRole(Role.AdminCode));

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CsrfHeaderName;
            options.Cookie.Name = CsrfCookieName;
            options.Cookie.HttpOnly = true;

            // Antiforgery refuses non-HTTPS requests when this is Always; the dev proxy speaks HTTP to
            // the API. Production is HTTPS-only (HSTS + redirection), so the cookie is Secure there.
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        AddRateLimitPolicies(services);
        return services;
    }

    public static ClaimsPrincipal CreatePrincipal(SessionPrincipal session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var claims = new List<Claim>
        {
            new(UserIdClaim, session.UserId.ToString()),
            new(SessionIdClaim, session.SessionId.ToString()),
        };
        claims.AddRange(session.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme, UserIdClaim, ClaimTypes.Role));
    }

    public static bool TryGetIds(ClaimsPrincipal? principal, out Guid userId, out Guid sessionId)
    {
        sessionId = Guid.Empty;
        return Guid.TryParse(principal?.FindFirstValue(UserIdClaim), out userId)
            & Guid.TryParse(principal?.FindFirstValue(SessionIdClaim), out sessionId);
    }

    /// <summary>Every authenticated request re-checks the user, session and roles in the database.</summary>
    private static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        if (!TryGetIds(context.Principal, out var userId, out var sessionId))
        {
            context.RejectPrincipal();
            return;
        }

        var roles = context.Principal!.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        var authentication = context.HttpContext.RequestServices.GetRequiredService<AccountAuthenticationService>();
        var valid = await authentication
            .ValidateSessionAsync(userId, sessionId, roles, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        if (!valid)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme).ConfigureAwait(false);
        }
    }

    private static Task WriteStatus(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    private static void AddRateLimitPolicies(IServiceCollection services)
    {
        foreach (var name in AccountsRateLimitPolicies.All)
        {
            services
                .AddOptions<RateLimitPolicyOptions>(name)
                .BindConfiguration($"{RateLimitPolicyOptions.SectionName}:{name}")
                .ValidateDataAnnotations()
                .ValidateOnStart();
        }

        services.AddRateLimiter(options =>
        {
            foreach (var name in AccountsRateLimitPolicies.All)
            {
                // Partitioned by the connection's remote IP only. Forwarded headers are not trusted
                // unless a known proxy is configured, so clients cannot choose their partition.
                options.AddPolicy(name, httpContext =>
                {
                    var settings = httpContext.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitPolicyOptions>>().Get(name);
                    var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PermitLimit,
                        Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                        QueueLimit = 0,
                    });
                });
            }
        });
    }
}

/// <summary>Named IP/endpoint rate-limit policies (configured under <c>RateLimiting:Policies</c>).</summary>
public static class AccountsRateLimitPolicies
{
    public const string Login = "login";
    public const string VerificationSend = "verification-send";
    public const string VerificationGuess = "verification-guess";
    public const string PasswordResetRequest = "password-reset-request";
    public const string PasswordResetSubmit = "password-reset-submit";

    public static IReadOnlyList<string> All { get; } = [Login, VerificationSend, VerificationGuess, PasswordResetRequest, PasswordResetSubmit];
}

public sealed class RateLimitPolicyOptions
{
    public const string SectionName = "RateLimiting:Policies";

    [Range(1, 100_000)]
    public int PermitLimit { get; set; }

    [Range(1, 86_400)]
    public int WindowSeconds { get; set; }
}
