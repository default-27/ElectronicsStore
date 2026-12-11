using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OnlineShop.Api.Tests;

/// <summary>
/// Hosts the API in memory. The connection string only satisfies startup validation:
/// these tests never open a database connection.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string environment;

    public ApiFactory() : this("Development")
    {
    }

    private ApiFactory(string environment) => this.environment = environment;

    public static ApiFactory ForEnvironment(string environment) => new(environment);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=onlineshop_unused_by_api_tests");
        UseRequiredTestSettings(builder);
    }

    /// <summary>Non-secret test values for settings that are secrets in real environments.</summary>
    public static void UseRequiredTestSettings(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseSetting("Accounts:ChallengeHmacKey", "test-only-challenge-hmac-key-0123456789abcdef");
        builder.UseSetting("Resend:ApiToken", "test-only-resend-token");
    }
}
