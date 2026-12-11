using System.Net;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Modules.Accounts.Application.Authentication;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;
using OnlineShop.Modules.Cart.Contracts;
using OnlineShop.Modules.Checkout.Contracts;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class AuthenticationAndSessionTests(AccountsTestApp app)
{
    [Fact] // FR-AUTH-021: same generic error for wrong password and unknown email
    public async Task Invalid_credentials_get_one_generic_error()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var other = app.NewBrowser();

        using var wrongPassword = await Flows.LoginAsync(other, account.Email, "Wrong-password-1");
        using var unknownEmail = await Flows.LoginAsync(other, Flows.NewEmail("unknown"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal("invalid_credentials", await Browser.ProblemCodeAsync(wrongPassword));
        Assert.Equal("invalid_credentials", await Browser.ProblemCodeAsync(unknownEmail));
    }

    [Fact] // FR-AUTH-022: 5 failures / 15 minutes per account, block expires, success clears the window
    public async Task Five_failed_logins_block_the_account_temporarily()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var attacker = app.NewBrowser();

        for (var i = 0; i < 5; i++)
        {
            using var failed = await Flows.LoginAsync(attacker, account.Email, "Wrong-password-1");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        using (var blocked = await Flows.LoginAsync(attacker, account.Email))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
        }

        app.Clock.Advance(TimeSpan.FromMinutes(15));
        using (var allowed = await Flows.LoginAsync(attacker, account.Email))
        {
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        Assert.Equal(0, await app.Database.ScalarAsync<int>("SELECT failed_login_count FROM accounts.users WHERE id = $1", account.UserId));
        Assert.Null(await app.Database.ScalarAsync<DateTime?>("SELECT login_blocked_until FROM accounts.users WHERE id = $1", account.UserId));
    }

    [Fact] // FR-AUTH-022 concurrency: parallel failures are all counted (no lost updates)
    public async Task Concurrent_failed_logins_are_counted_exactly()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var attacker = app.NewBrowser();
        _ = await attacker.CsrfTokenAsync();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Flows.LoginAsync(attacker, account.Email, "Wrong-password-1")));

        Assert.Equal(4, await app.Database.ScalarAsync<int>("SELECT failed_login_count FROM accounts.users WHERE id = $1", account.UserId));
        foreach (var attempt in attempts)
        {
            attempt.Dispose();
        }
    }

    [Fact] // FR-AUTH-025, FR-AUTH-029: independent device sessions, revocation is immediate
    public async Task Devices_have_independent_sessions_and_revoking_one_takes_effect_immediately()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var phone = app.NewBrowser();
        using (var login = await Flows.LoginAsync(phone, account.Email, deviceName: "Phone"))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using var list = await account.Browser.GetAsync("/api/accounts/sessions");
        using var json = await Browser.ReadJsonAsync(list);
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        var phoneSession = items.Single(i => i.GetProperty("deviceName").GetString() == "Phone").GetProperty("sessionId").GetGuid();

        using (var revoke = await account.Browser.DeleteAsync($"/api/accounts/sessions/{phoneSession}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        }

        using var phoneProfile = await phone.GetAsync("/api/accounts/profile");
        using var laptopProfile = await account.Browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, phoneProfile.StatusCode);
        Assert.Equal(HttpStatusCode.OK, laptopProfile.StatusCode);
    }

    [Fact] // FR-AUTH-005/029: users cannot revoke another user's session
    public async Task Another_users_session_is_not_found()
    {
        var owner = await Flows.CreateSignedInAccountAsync(app);
        var other = await Flows.CreateSignedInAccountAsync(app);
        var otherSession = await app.Database.ScalarAsync<Guid>("SELECT id FROM accounts.user_sessions WHERE user_id = $1", other.UserId);

        using var response = await owner.Browser.DeleteAsync($"/api/accounts/sessions/{otherSession}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var stillValid = await other.Browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.OK, stillValid.StatusCode);
    }

    [Fact] // FR-AUTH-023, 026, 027, 028
    public async Task Refresh_is_only_allowed_after_the_short_session_expires()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);

        using (var early = await account.Browser.SendAsync(HttpMethod.Post, "/api/accounts/refresh", null, withCsrf: false))
        {
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
            Assert.Equal("session_still_valid", await Browser.ProblemCodeAsync(early));
        }

        app.Clock.Advance(TimeSpan.FromMinutes(31));
        using (var expired = await account.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        }

        using (var refresh = await account.Browser.SendAsync(HttpMethod.Post, "/api/accounts/refresh", null, withCsrf: false))
        {
            Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        }

        using var profile = await account.Browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal(1L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_sessions WHERE user_id = $1", account.UserId));
    }

    [Fact] // FR-AUTH-032: the long-lived session expires after 30 days regardless of refreshes
    public async Task Refresh_fails_after_the_device_session_expires()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);

        app.Clock.Advance(TimeSpan.FromDays(30) + TimeSpan.FromMinutes(1));
        using var refresh = await account.Browser.SendAsync(HttpMethod.Post, "/api/accounts/refresh", null, withCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal("session_invalid", await Browser.ProblemCodeAsync(refresh));
    }

    [Fact] // FR-AUTH-030, 030A, 030B, 030C
    public async Task Logout_revokes_this_device_and_clears_the_cart()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        var sessionId = await app.Database.ScalarAsync<Guid>("SELECT id FROM accounts.user_sessions WHERE user_id = $1", account.UserId);

        using (var logout = await account.Browser.PostAsync("/api/accounts/logout"))
        {
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        }

        Assert.Equal("LOGOUT", await app.Database.ScalarAsync<string>("SELECT revoke_reason FROM accounts.user_sessions WHERE id = $1", sessionId));
        using (var profile = await account.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
        }

        app.Clock.Advance(TimeSpan.FromMinutes(31));
        using (var refresh = await account.Browser.SendAsync(HttpMethod.Post, "/api/accounts/refresh", null, withCsrf: false))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        Assert.Contains(app.Published.OfType<ClearCart>(), m => m.UserId == account.UserId && m.Reason == ClearCartReasons.Logout);
        Assert.Contains(
            app.Published.OfType<CancelPreConfirmCheckout>(),
            m => m.UserId == account.UserId && m.RequestingSessionId == sessionId && m.Scope == CheckoutCancellationScope.Device);
    }

    [Fact] // FR-AUTH-031
    public async Task Logout_all_revokes_every_device()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        using var second = app.NewBrowser();
        using (var login = await Flows.LoginAsync(second, account.Email))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using (var logoutAll = await account.Browser.PostAsync("/api/accounts/logout-all"))
        {
            Assert.Equal(HttpStatusCode.NoContent, logoutAll.StatusCode);
        }

        using var secondProfile = await second.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, secondProfile.StatusCode);
        Assert.Equal(0L, await app.Database.ScalarAsync<long>(
            "SELECT count(*) FROM accounts.user_sessions WHERE user_id = $1 AND revoked_at IS NULL", account.UserId));
        Assert.Contains(
            app.Published.OfType<CancelPreConfirmCheckout>(),
            m => m.UserId == account.UserId && m.Scope == CheckoutCancellationScope.AllDevices);
    }

    [Fact] // Refresh vs revocation race: a revoked session is never renewed
    public async Task Refresh_cannot_revive_a_session_revoked_concurrently()
    {
        for (var round = 0; round < 5; round++)
        {
            using var scope = app.Factory.Services.CreateScope();
            var auth = scope.ServiceProvider.GetRequiredService<AccountAuthenticationService>();
            var account = await Flows.CreateSignedInAccountAsync(app);
            var login = await auth.LoginAsync(new LoginCommand(account.Email, account.Password, "race", null, null), TestContext.Current.CancellationToken);
            Assert.True(login.IsSuccess);
            var session = login.Value;

            async Task<bool> RefreshAsync()
            {
                using var s = app.Factory.Services.CreateScope();
                var result = await s.ServiceProvider.GetRequiredService<AccountAuthenticationService>()
                    .RefreshAsync(session.Principal.SessionId, session.SessionSecret, false, TestContext.Current.CancellationToken);
                return result.IsSuccess;
            }

            async Task RevokeAllAsync()
            {
                using var s = app.Factory.Services.CreateScope();
                await s.ServiceProvider.GetRequiredService<AccountAuthenticationService>()
                    .LogoutAllAsync(account.UserId, TestContext.Current.CancellationToken);
            }

            await Task.WhenAll(RefreshAsync(), RevokeAllAsync(), RefreshAsync());

            Assert.False(await RefreshAsync());
            Assert.False(await auth.ValidateSessionAsync(account.UserId, session.Principal.SessionId, session.Principal.Roles, TestContext.Current.CancellationToken));
            Assert.NotNull(await app.Database.ScalarAsync<DateTime?>("SELECT revoked_at FROM accounts.user_sessions WHERE id = $1", session.Principal.SessionId));
        }
    }

    [Fact] // Anonymous callers get 401 on protected endpoints
    public async Task Anonymous_requests_to_protected_endpoints_are_unauthorized()
    {
        using var browser = app.NewBrowser();

        using var profile = await browser.GetAsync("/api/accounts/profile");
        using var addresses = await browser.GetAsync("/api/accounts/addresses");

        Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, addresses.StatusCode);
    }
}
