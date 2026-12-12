using OnlineShop.BuildingBlocks.Infrastructure.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Infrastructure.Persistence;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

/// <summary>The API host on a disposable PostgreSQL database, with a test clock, captured emails and recorded messages.</summary>
public sealed class AccountsTestApp : IAsyncLifetime, IApiTestHost
{
    public TestDatabase Database { get; private set; } = null!;

    public AccountsApiFactory Factory { get; private set; } = null!;

    public TestClock Clock => Factory.Clock;

    public CapturingEmailSender Emails => Factory.Emails;

    public PublishedMessages Published => Factory.Published;

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(ModuleMigration.For<AccountsDbContext>(AccountsDbContext.Schema, options => new AccountsDbContext(options)));
        Factory = new AccountsApiFactory(Database.ConnectionString);
        _ = Factory.Server;
    }

    public async ValueTask DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        if (Database is not null)
        {
            await Database.DropAsync();
        }
    }

    /// <summary>A new "device": its own cookie jar, talking HTTPS so Secure cookies are kept.</summary>
    public Browser NewBrowser() => new(Factory.CreateBrowserClient());
}

public sealed class AccountsApiFactory(string connectionString, IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();

    public CapturingEmailSender Emails { get; } = new();

    public PublishedMessages Published { get; } = new();

    public HttpClient CreateBrowserClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = true,
        AllowAutoRedirect = false,
    });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.UseSetting("Accounts:ChallengeHmacKey", "integration-test-hmac-key-0123456789abcdef");
        builder.UseSetting("Accounts:PasswordHashing:Iterations", "1000");
        builder.UseSetting("Resend:ApiToken", "integration-test-token");
        foreach (var policy in new[] { "login", "verification-send", "verification-guess", "password-reset-request", "password-reset-submit" })
        {
            builder.UseSetting($"RateLimiting:Policies:{policy}:PermitLimit", "100000");
        }

        foreach (var (key, value) in settings ?? new Dictionary<string, string>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IAccountsMessagePublisher>();
            services.AddScoped<IAccountsMessagePublisher>(provider =>
                new RecordingPublisher(provider.GetRequiredService<ModuleBusOutbox<AccountsDbContext>>().PublishEndpoint, Published));
        });
    }
}
