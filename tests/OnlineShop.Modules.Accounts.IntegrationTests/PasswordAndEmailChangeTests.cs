using System.Net;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class PasswordAndEmailChangeTests(AccountsTestApp app)
{
    private const string NewPassword = "An0ther-secret-pass";

    [Fact] // FR-PASS-001, 002, 010, 011
    public async Task Changing_the_password_requires_the_current_one_and_revokes_sessions_without_cooldown()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var otherDevice = app.NewBrowser();
        using (var login = await Flows.LoginAsync(otherDevice, account.Email))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using (var wrong = await account.Browser.PostAsync("/api/accounts/password/change", new { currentPassword = "nope-nope-nope", newPassword = NewPassword }))
        {
            Assert.Equal("current_password_invalid", await Browser.ProblemCodeAsync(wrong));
        }

        using (var change = await account.Browser.PostAsync("/api/accounts/password/change", new { currentPassword = account.Password, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        }

        using (var other = await otherDevice.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
        }

        using (var oldPassword = await Flows.LoginAsync(account.Browser, account.Email))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        }

        using (var relogin = await Flows.LoginAsync(account.Browser, account.Email, NewPassword))
        {
            Assert.Equal(HttpStatusCode.OK, relogin.StatusCode);
        }

        using var again = await account.Browser.PostAsync("/api/accounts/password/change", new { currentPassword = NewPassword, newPassword = account.Password });
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
    }

    [Fact] // FR-PASS-003, 004, 006
    public async Task Forgot_and_reset_password_with_a_single_use_token()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);

        using (var forgot = await account.Browser.PostAsync("/api/accounts/password/forgot", new { email = account.Email }))
        {
            Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        }

        var token = Flows.ResetTokenFrom(await app.Emails.WaitForAsync(account.Email, AccountEmailService.PasswordResetTemplate));
        using (var reset = await account.Browser.PostAsync("/api/accounts/password/reset", new { email = account.Email, token, newPassword = NewPassword }))
        {
            Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        }

        using (var oldSession = await account.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
        }

        using (var reuse = await account.Browser.PostAsync("/api/accounts/password/reset", new { email = account.Email, token, newPassword = "Yet-another-pass1" }))
        {
            Assert.Equal("reset_token_invalid", await Browser.ProblemCodeAsync(reuse));
        }

        using var login = await Flows.LoginAsync(account.Browser, account.Email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact] // FR-PASS-005
    public async Task Reset_tokens_expire()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using (var forgot = await account.Browser.PostAsync("/api/accounts/password/forgot", new { email = account.Email }))
        {
            Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        }

        var token = Flows.ResetTokenFrom(await app.Emails.WaitForAsync(account.Email, AccountEmailService.PasswordResetTemplate));
        app.Clock.Advance(TimeSpan.FromMinutes(31));

        using var reset = await account.Browser.PostAsync("/api/accounts/password/reset", new { email = account.Email, token, newPassword = NewPassword });
        Assert.Equal("reset_token_invalid", await Browser.ProblemCodeAsync(reset));
    }

    [Fact] // FR-PASS-007, 008, 009, 012
    public async Task Email_change_requires_reverification_revokes_sessions_and_has_a_cooldown()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        var newEmail = Flows.NewEmail("changed");

        using (var request = await account.Browser.PostAsync("/api/accounts/email/change", new { newEmail, currentPassword = account.Password }))
        {
            Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
        }

        using (var revoked = await account.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        }

        using (var pending = await Flows.LoginAsync(account.Browser, account.Email))
        {
            Assert.Equal("email_not_verified", await Browser.ProblemCodeAsync(pending));
        }

        Assert.Equal(account.Email, await app.Database.ScalarAsync<string>("SELECT email FROM accounts.users WHERE id = $1", account.UserId));

        var code = Flows.CodeFrom(await app.Emails.WaitForAsync(newEmail, AccountEmailService.EmailChangeTemplate));
        using (var confirm = await account.Browser.PostAsync("/api/accounts/email/confirm", new { currentEmail = account.Email, code }))
        {
            Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        }

        using (var oldEmail = await Flows.LoginAsync(account.Browser, account.Email))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, oldEmail.StatusCode);
        }

        using (var login = await Flows.LoginAsync(account.Browser, newEmail))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using var tooSoon = await account.Browser.PostAsync("/api/accounts/email/change", new { newEmail = Flows.NewEmail("third"), currentPassword = account.Password });
        Assert.Equal(HttpStatusCode.Conflict, tooSoon.StatusCode);
        Assert.Equal("email_change_cooldown", await Browser.ProblemCodeAsync(tooSoon));
    }

    [Fact] // FR-AUTH-003 applies to email change too
    public async Task Cannot_change_to_an_email_that_is_already_used()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        var other = await Flows.CreateSignedInAccountAsync(app);

        using var request = await account.Browser.PostAsync("/api/accounts/email/change", new { newEmail = other.Email, currentPassword = account.Password });

        Assert.Equal(HttpStatusCode.Conflict, request.StatusCode);
        Assert.Equal("email_taken", await Browser.ProblemCodeAsync(request));
        using var stillSignedIn = await account.Browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.OK, stillSignedIn.StatusCode);
    }
}
