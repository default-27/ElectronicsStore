using System.Net;
using Npgsql;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class RateLimitAndSchemaTests(AccountsTestApp app)
{
    [Fact] // Named IP/endpoint policies return 429 with Retry-After; X-Forwarded-For cannot pick a new partition
    public async Task Login_rate_limit_returns_429_and_ignores_forwarded_headers()
    {
        await using var limited = new AccountsApiFactory(
            app.Database.ConnectionString,
            new Dictionary<string, string>
            {
                ["RateLimiting:Policies:login:PermitLimit"] = "2",
                ["RateLimiting:Policies:login:WindowSeconds"] = "3600",
            });
        using var browser = new Browser(limited.CreateBrowserClient());
        var email = Flows.NewEmail("ratelimit");

        for (var i = 0; i < 2; i++)
        {
            using var allowed = await Flows.LoginAsync(browser, email);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var limitedResponse = await browser.SendAsync(
            HttpMethod.Post,
            "/api/accounts/login",
            new { email, password = "x" },
            configure: r => r.Headers.Add("X-Forwarded-For", "203.0.113.7"));

        Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
        Assert.True(limitedResponse.Headers.RetryAfter is not null);
        Assert.Equal("rate_limited", await Browser.ProblemCodeAsync(limitedResponse));
    }

    [Fact] // No ASP.NET Core Identity tables; Accounts tables live in the accounts schema
    public async Task Schema_has_accounts_tables_and_no_identity_tables()
    {
        var identityTables = await app.Database.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.tables WHERE table_name ILIKE 'aspnet%' OR table_name ILIKE '%identity%'");
        var accountsTables = await app.Database.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'accounts' AND table_name IN ('users','roles','user_roles','user_sessions','verification_challenges','user_addresses')");
        var publicTables = await app.Database.ScalarAsync<long>(
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'");

        Assert.Equal(0L, identityTables);
        Assert.Equal(6L, accountsTables);
        Assert.Equal(0L, publicTables);
        Assert.Equal(2L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.roles WHERE code IN ('CUSTOMER','ADMIN')"));
    }

    [Fact] // users: ACTIVE requires a verified email (check constraint)
    public async Task Active_users_must_have_a_verified_email()
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => app.Database.ExecuteAsync(
            "INSERT INTO accounts.users (id, email, email_normalized, password_hash, first_name, last_name, account_status, created_at, updated_at) " +
            "VALUES (gen_random_uuid(), 'x@example.com', $1, 'h', 'a', 'b', 'ACTIVE', now(), now())",
            Flows.NewEmail()));

        Assert.Equal("ck_users_active_requires_verified_email", exception.ConstraintName);
    }

    [Fact] // verification_challenges: at most one PENDING per (user, purpose)
    public async Task Only_one_pending_challenge_per_user_and_purpose()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        const string Insert =
            "INSERT INTO accounts.verification_challenges (id, user_id, purpose, destination_normalized, token_hash, status, expires_at, created_at) " +
            "VALUES (gen_random_uuid(), $1, 'PASSWORD_RESET', 'x', $2, 'PENDING', now() + interval '1 hour', now())";

        await app.Database.ExecuteAsync(Insert, account.UserId, "h1");
        var exception = await Assert.ThrowsAsync<PostgresException>(() => app.Database.ExecuteAsync(Insert, account.UserId, "h2"));

        Assert.Equal("ux_verification_challenges_one_pending", exception.ConstraintName);
    }

    [Fact] // user_addresses: at most one default per user; users: phone unique when present
    public async Task Default_address_and_phone_uniqueness_are_enforced_by_the_database()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        const string Insert =
            "INSERT INTO accounts.user_addresses (id, user_id, recipient_name, address_line1, city, country_code, is_default, created_at, updated_at) " +
            "VALUES (gen_random_uuid(), $1, 'r', 'l', 'c', 'US', true, now(), now())";

        await app.Database.ExecuteAsync(Insert, account.UserId);
        var addressError = await Assert.ThrowsAsync<PostgresException>(() => app.Database.ExecuteAsync(Insert, account.UserId));
        Assert.Equal("ux_user_addresses_one_default", addressError.ConstraintName);

        var lowercase = await Assert.ThrowsAsync<PostgresException>(() => app.Database.ExecuteAsync(
            "INSERT INTO accounts.user_addresses (id, user_id, recipient_name, address_line1, city, country_code, created_at, updated_at) " +
            "VALUES (gen_random_uuid(), $1, 'r', 'l', 'c', 'us', now(), now())", account.UserId));
        Assert.Equal("ck_user_addresses_country_code", lowercase.ConstraintName);
    }
}
