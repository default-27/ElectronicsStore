using System.Net;
using System.Text.RegularExpressions;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

public sealed record TestAccount(Guid UserId, string Email, string Password, Browser Browser);

/// <summary>Common multi-step flows, performed through the public HTTP API.</summary>
public static partial class Flows
{
    public const string Password = "Sup3r-secret-pass";

    public static string NewEmail(string prefix = "user") => $"{prefix}.{Guid.NewGuid():N}@example.com";

    public static async Task<HttpResponseMessage> RegisterAsync(Browser browser, string email, string password = Password, string? phone = null) =>
        await browser.PostAsync("/api/accounts/register", new { email, password, firstName = "Jane", lastName = "Doe", phone });

    public static string CodeFrom(EmailMessage email) => CodePattern().Match(email.TextBody).Value;

    public static string ResetTokenFrom(EmailMessage email) =>
        Uri.UnescapeDataString(ResetTokenPattern().Match(email.TextBody).Groups[1].Value);

    public static async Task<HttpResponseMessage> LoginAsync(Browser browser, string email, string password = Password, string? deviceName = null) =>
        await browser.PostAsync("/api/accounts/login", new { email, password, deviceName });

    /// <summary>Registers, verifies the email with the emailed code and signs in.</summary>
    public static async Task<TestAccount> CreateSignedInAccountAsync(AccountsTestApp app, string? phone = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        var browser = app.NewBrowser();
        var email = NewEmail();

        using (var register = await RegisterAsync(browser, email, phone: phone))
        {
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        }

        var code = CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));
        using (var verify = await browser.PostAsync("/api/accounts/verify-email", new { email, code }))
        {
            Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);
        }

        using var login = await LoginAsync(browser, email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = await Browser.ReadJsonAsync(login);
        return new TestAccount(json.RootElement.GetProperty("userId").GetGuid(), email, Password, browser);
    }

    public static async Task GrantAdminInDatabaseAsync(AccountsTestApp app, Guid userId)
    {
        ArgumentNullException.ThrowIfNull(app);
        await app.Database.ExecuteAsync(
            "INSERT INTO accounts.user_roles (user_id, role_id, created_at) VALUES ($1, '0193a1f0-0000-7000-8000-000000000002', now())",
            userId);
    }

    [GeneratedRegex(@"\b\d{6}\b")]
    private static partial Regex CodePattern();

    [GeneratedRegex(@"token=([^\s&]+)")]
    private static partial Regex ResetTokenPattern();
}
