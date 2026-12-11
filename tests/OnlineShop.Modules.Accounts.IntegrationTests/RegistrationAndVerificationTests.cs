using System.Net;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class RegistrationAndVerificationTests(AccountsTestApp app)
{
    [Fact] // FR-AUTH-001, 004, 005, 006, 007, FR-EMAIL-001, 002, 003
    public async Task Register_verify_and_sign_in()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();

        using var register = await Flows.RegisterAsync(browser, email);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var storedHash = await app.Database.ScalarAsync<string>("SELECT password_hash FROM accounts.users WHERE email_normalized = $1", email);
        Assert.StartsWith("pbkdf2-sha256$", storedHash, StringComparison.Ordinal);
        Assert.DoesNotContain(Flows.Password, storedHash!, StringComparison.Ordinal);
        Assert.Equal("PENDING_EMAIL_VERIFICATION", await app.Database.ScalarAsync<string>("SELECT account_status FROM accounts.users WHERE email_normalized = $1", email));

        using (var blocked = await Flows.LoginAsync(browser, email))
        {
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
            Assert.Equal("email_not_verified", await Browser.ProblemCodeAsync(blocked));
        }

        var code = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));
        var tokenHash = await app.Database.ScalarAsync<string>(
            "SELECT c.token_hash FROM accounts.verification_challenges c JOIN accounts.users u ON u.id = c.user_id WHERE u.email_normalized = $1", email);
        Assert.NotEqual(code, tokenHash);

        using (var verify = await browser.PostAsync("/api/accounts/verify-email", new { email, code }))
        {
            Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);
        }

        using var login = await Flows.LoginAsync(browser, email.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var profile = await browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        using var json = await Browser.ReadJsonAsync(profile);
        Assert.Equal("Jane", json.RootElement.GetProperty("firstName").GetString());
        Assert.Equal("CUSTOMER", json.RootElement.GetProperty("roles")[0].GetString());
    }

    [Fact] // FR-AUTH-002, FR-AUTH-002A
    public async Task Email_and_names_are_required()
    {
        using var browser = app.NewBrowser();

        using var noEmail = await browser.PostAsync("/api/accounts/register", new { password = Flows.Password, firstName = "A", lastName = "B" });
        using var noName = await browser.PostAsync("/api/accounts/register", new { email = Flows.NewEmail(), password = Flows.Password, lastName = "B" });
        using var weak = await browser.PostAsync("/api/accounts/register", new { email = Flows.NewEmail(), password = "short", firstName = "A", lastName = "B" });

        Assert.Equal(HttpStatusCode.BadRequest, noEmail.StatusCode);
        Assert.Equal("email_required", await Browser.ProblemCodeAsync(noEmail));
        Assert.Equal("firstName_required", await Browser.ProblemCodeAsync(noName));
        Assert.Equal("password_length", await Browser.ProblemCodeAsync(weak));
    }

    [Fact] // FR-AUTH-003 (case-insensitive)
    public async Task Email_must_be_unique()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();
        using var first = await Flows.RegisterAsync(browser, email);
        using var second = await Flows.RegisterAsync(browser, email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("email_taken", await Browser.ProblemCodeAsync(second));
    }

    [Fact] // FR-AUTH-003 under concurrency + Bus Outbox atomicity: only the committed registration emails a code
    public async Task Concurrent_duplicate_registrations_create_one_account_and_one_email()
    {
        var email = Flows.NewEmail();
        var browsers = Enumerable.Range(0, 5).Select(_ => app.NewBrowser()).ToList();

        var responses = await Task.WhenAll(browsers.Select(b => Flows.RegisterAsync(b, email)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.Created), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.users WHERE email_normalized = $1", email));
        await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate);
        await Task.Delay(1500, TestContext.Current.CancellationToken); // let any (incorrect) extra outbox message surface
        Assert.Equal(1, app.Emails.Count(email, AccountEmailService.EmailVerificationTemplate));

        foreach (var response in responses)
        {
            response.Dispose();
        }

        browsers.ForEach(b => b.Dispose());
    }

    [Fact] // FR-EMAIL-004, FR-EMAIL-008
    public async Task Wrong_codes_are_rejected_and_the_challenge_locks_after_five_attempts()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();
        using var _ = await Flows.RegisterAsync(browser, email);
        var code = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < 4; i++)
        {
            using var attempt = await browser.PostAsync("/api/accounts/verify-email", new { email, code = wrong });
            Assert.Equal("code_invalid", await Browser.ProblemCodeAsync(attempt));
        }

        using (var fifth = await browser.PostAsync("/api/accounts/verify-email", new { email, code = wrong }))
        {
            Assert.Equal("code_locked", await Browser.ProblemCodeAsync(fifth));
        }

        using var correctButLocked = await browser.PostAsync("/api/accounts/verify-email", new { email, code });
        Assert.Equal(HttpStatusCode.BadRequest, correctButLocked.StatusCode);
    }

    [Fact] // FR-EMAIL-008 under concurrency: parallel guesses cannot exceed the attempt limit
    public async Task Concurrent_wrong_guesses_are_counted_without_lost_updates()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();
        using var _ = await Flows.RegisterAsync(browser, email);
        var code = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));
        var wrong = code == "000000" ? "111111" : "000000";

        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => browser.PostAsync("/api/accounts/verify-email", new { email, code = wrong })));

        Assert.Equal(5, await app.Database.ScalarAsync<int>(
            "SELECT c.attempt_count FROM accounts.verification_challenges c JOIN accounts.users u ON u.id = c.user_id WHERE u.email_normalized = $1", email));
        Assert.Equal("LOCKED", await app.Database.ScalarAsync<string>(
            "SELECT c.status FROM accounts.verification_challenges c JOIN accounts.users u ON u.id = c.user_id WHERE u.email_normalized = $1", email));
        foreach (var attempt in attempts)
        {
            attempt.Dispose();
        }
    }

    [Fact] // FR-EMAIL-005
    public async Task Expired_codes_are_rejected()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();
        using var _ = await Flows.RegisterAsync(browser, email);
        var code = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));

        app.Clock.Advance(TimeSpan.FromMinutes(31));
        using var verify = await browser.PostAsync("/api/accounts/verify-email", new { email, code });

        Assert.Equal("code_expired", await Browser.ProblemCodeAsync(verify));
    }

    [Fact] // FR-EMAIL-006, FR-EMAIL-007
    public async Task Resending_replaces_the_code_and_a_used_code_cannot_be_reused()
    {
        using var browser = app.NewBrowser();
        var email = Flows.NewEmail();
        using var _ = await Flows.RegisterAsync(browser, email);
        var first = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate));

        using (var resend = await browser.PostAsync("/api/accounts/verification/resend", new { email }))
        {
            Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        }

        var second = Flows.CodeFrom(await app.Emails.WaitForAsync(email, AccountEmailService.EmailVerificationTemplate, index: 1));
        Assert.Equal(1L, await app.Database.ScalarAsync<long>(
            "SELECT count(*) FROM accounts.verification_challenges c JOIN accounts.users u ON u.id = c.user_id WHERE u.email_normalized = $1 AND c.status = 'PENDING'", email));

        if (first != second)
        {
            using var old = await browser.PostAsync("/api/accounts/verify-email", new { email, code = first });
            Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        }

        using (var ok = await browser.PostAsync("/api/accounts/verify-email", new { email, code = second }))
        {
            Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        }

        using var reuse = await browser.PostAsync("/api/accounts/verify-email", new { email, code = second });
        Assert.Equal("code_invalid", await Browser.ProblemCodeAsync(reuse));
    }

    [Fact] // No account enumeration through resend/forgot
    public async Task Resend_and_forgot_password_accept_unknown_emails_without_disclosure()
    {
        using var browser = app.NewBrowser();
        var unknown = Flows.NewEmail("nobody");

        using var resend = await browser.PostAsync("/api/accounts/verification/resend", new { email = unknown });
        using var forgot = await browser.PostAsync("/api/accounts/password/forgot", new { email = unknown });

        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
    }

    [Fact] // CSRF protection for cookie authentication
    public async Task Unsafe_requests_without_a_csrf_token_are_rejected()
    {
        using var browser = app.NewBrowser();

        using var response = await browser.SendAsync(HttpMethod.Post, "/api/accounts/login", new { email = Flows.NewEmail(), password = "x" }, withCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("csrf_invalid", await Browser.ProblemCodeAsync(response));
    }
}
