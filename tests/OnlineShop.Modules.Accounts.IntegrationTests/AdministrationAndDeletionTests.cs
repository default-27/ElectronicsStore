using System.Net;
using OnlineShop.Modules.Accounts.Contracts;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;
using OnlineShop.Modules.Cart.Contracts;
using OnlineShop.Modules.Checkout.Contracts;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class AdministrationAndDeletionTests(AccountsTestApp app)
{
    private async Task<TestAccount> CreateAdminAsync()
    {
        var admin = await Flows.CreateSignedInAccountAsync(app);
        await Flows.GrantAdminInDatabaseAsync(app, admin.UserId);
        using (var relogin = await Flows.LoginAsync(admin.Browser, admin.Email))
        {
            Assert.Equal(HttpStatusCode.OK, relogin.StatusCode);
        }

        return admin;
    }

    [Fact] // CUSTOMER cannot call ADMIN endpoints
    public async Task Customers_are_forbidden_from_admin_endpoints()
    {
        var customer = await Flows.CreateSignedInAccountAsync(app);

        using var response = await customer.Browser.PostAsync($"/api/accounts/admin/users/{customer.UserId}/roles/ADMIN");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(1L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_roles WHERE user_id = $1", customer.UserId));
    }

    [Fact] // Role changes invalidate stale role claims
    public async Task Role_changes_revoke_the_target_users_sessions()
    {
        var admin = await CreateAdminAsync();
        var target = await Flows.CreateSignedInAccountAsync(app);

        using (var grant = await admin.Browser.PostAsync($"/api/accounts/admin/users/{target.UserId}/roles/ADMIN"))
        {
            Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);
        }

        using (var stale = await target.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        }

        using var relogin = await Flows.LoginAsync(target.Browser, target.Email);
        using var json = await Browser.ReadJsonAsync(relogin);
        Assert.Equal(["ADMIN", "CUSTOMER"], json.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToArray());
    }

    [Fact] // A stale role claim is rejected even if the sessions were not revoked
    public async Task Credentials_with_roles_that_no_longer_match_the_database_are_rejected()
    {
        var admin = await CreateAdminAsync();

        await app.Database.ExecuteAsync(
            "DELETE FROM accounts.user_roles WHERE user_id = $1 AND role_id = '0193a1f0-0000-7000-8000-000000000002'", admin.UserId);

        using var response = await admin.Browser.GetAsync("/api/accounts/profile");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact] // FR-AUTH-008
    public async Task Suspended_accounts_lose_access_and_cannot_sign_in_until_reactivated()
    {
        var admin = await CreateAdminAsync();
        var target = await Flows.CreateSignedInAccountAsync(app);

        using (var suspend = await admin.Browser.PostAsync($"/api/accounts/admin/users/{target.UserId}/suspend"))
        {
            Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);
        }

        using (var profile = await target.Browser.GetAsync("/api/accounts/profile"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
        }

        using (var login = await Flows.LoginAsync(target.Browser, target.Email))
        {
            Assert.Equal("account_inactive", await Browser.ProblemCodeAsync(login));
        }

        using (var reactivate = await admin.Browser.PostAsync($"/api/accounts/admin/users/{target.UserId}/reactivate"))
        {
            Assert.Equal(HttpStatusCode.NoContent, reactivate.StatusCode);
        }

        using var again = await Flows.LoginAsync(target.Browser, target.Email);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact] // FR-ACCOUNT-DEL-001..005
    public async Task Deleting_an_account_anonymizes_it_and_revokes_everything()
    {
        var account = await Flows.CreateSignedInAccountAsync(app, phone: $"+4420794{Random.Shared.Next(10000, 99999)}");
        using (var address = await account.Browser.PostAsync("/api/accounts/addresses", new { recipientName = "Jane", addressLine1 = "1 St", city = "C", countryCode = "GB" }))
        {
            Assert.Equal(HttpStatusCode.Created, address.StatusCode);
        }

        using (var wrong = await account.Browser.PostAsync("/api/accounts/account/delete", new { currentPassword = "wrong-password" }))
        {
            Assert.Equal("current_password_invalid", await Browser.ProblemCodeAsync(wrong));
        }

        using (var delete = await account.Browser.PostAsync("/api/accounts/account/delete", new { currentPassword = account.Password }))
        {
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        }

        Assert.Equal("DELETED", await app.Database.ScalarAsync<string>("SELECT account_status FROM accounts.users WHERE id = $1", account.UserId));
        Assert.EndsWith("@deleted.invalid", await app.Database.ScalarAsync<string>("SELECT email FROM accounts.users WHERE id = $1", account.UserId), StringComparison.Ordinal);
        Assert.Null(await app.Database.ScalarAsync<string>("SELECT phone_e164 FROM accounts.users WHERE id = $1", account.UserId));
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_addresses WHERE user_id = $1", account.UserId));
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_roles WHERE user_id = $1", account.UserId));
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_sessions WHERE user_id = $1 AND revoked_at IS NULL", account.UserId));
        Assert.Equal(0L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.verification_challenges WHERE user_id = $1 AND status = 'PENDING'", account.UserId));

        using (var login = await Flows.LoginAsync(account.Browser, account.Email))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        }

        Assert.Contains(app.Published.OfType<UserAccountDeleted>(), m => m.UserId == account.UserId);
        Assert.Contains(app.Published.OfType<ClearCart>(), m => m.UserId == account.UserId && m.Reason == ClearCartReasons.AccountDeleted);
        Assert.Contains(app.Published.OfType<CancelPreConfirmCheckout>(), m => m.UserId == account.UserId && m.Scope == CheckoutCancellationScope.AllDevices);

        // The email can be registered again because the retained row no longer holds it.
        using var browser = app.NewBrowser();
        using var reRegister = await Flows.RegisterAsync(browser, account.Email);
        Assert.Equal(HttpStatusCode.Created, reRegister.StatusCode);
    }
}
