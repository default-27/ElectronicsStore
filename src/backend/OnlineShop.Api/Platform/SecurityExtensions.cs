namespace OnlineShop.Api.Platform;

/// <summary>
/// Extension points for ASP.NET Core's built-in Authentication, Authorization and Rate Limiting
/// middleware. No authentication scheme, roles, policies or rate-limit thresholds are defined here:
/// Accounts adds them in Phase 01 once credential transport (cookie vs bearer) is approved.
/// ASP.NET Core Identity is intentionally not used.
/// </summary>
public static class SecurityExtensions
{
    public static IServiceCollection AddPlatformSecurity(this IServiceCollection services)
    {
        services.AddAuthentication();
        services.AddAuthorization();
        services.AddRateLimiter(options => options.RejectionStatusCode = StatusCodes.Status429TooManyRequests);

        return services;
    }

    public static IApplicationBuilder UsePlatformSecurity(this IApplicationBuilder app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        return app;
    }
}
