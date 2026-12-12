using System.Collections.Concurrent;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OnlineShop.Modules.Accounts.Infrastructure.Persistence;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.Infrastructure.Persistence;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Catalog.IntegrationTests.Infrastructure;

/// <summary>
/// The API host on a disposable PostgreSQL database (Accounts + Catalog migrations), with a test clock, captured
/// emails (for sign-in), a controllable media storage fake, and a recorder of Catalog events actually delivered
/// by the Bus Outbox.
/// </summary>
public sealed class CatalogTestApp : IAsyncLifetime, IApiTestHost
{
    private readonly SemaphoreSlim adminGate = new(1, 1);
    private HostReceiveEndpointHandle? eventsEndpoint;
    private TestAccount? admin;

    public TestDatabase Database { get; private set; } = null!;

    public CatalogApiFactory Factory { get; private set; } = null!;

    public CapturingEmailSender Emails => Factory.Emails;

    public FakeMediaStorage Storage => Factory.Storage;

    public DeliveredEvents Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(
            ModuleMigration.For<AccountsDbContext>(AccountsDbContext.Schema, options => new AccountsDbContext(options)),
            ModuleMigration.For<CatalogDbContext>(CatalogDbContext.Schema, options => new CatalogDbContext(options)));
        Factory = new CatalogApiFactory(Database.ConnectionString);
        _ = Factory.Server;

        // A test-only endpoint subscribed to Catalog events: records what the outbox really delivered.
        var bus = Factory.Services.GetRequiredService<IBus>();
        eventsEndpoint = bus.ConnectReceiveEndpoint("catalog-integration-test-events", endpoint =>
        {
            endpoint.Handler<ProductVariantCreated>(context =>
            {
                Events.Add(context.Message);
                return Task.CompletedTask;
            });
            endpoint.Handler<ProductVariantPurchasabilityChanged>(context =>
            {
                Events.Add(context.Message);
                return Task.CompletedTask;
            });
        });
        await eventsEndpoint.Ready;
    }

    public async ValueTask DisposeAsync()
    {
        if (eventsEndpoint is not null)
        {
            await eventsEndpoint.StopAsync();
        }

        admin?.Browser.Dispose();
        adminGate.Dispose();
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }

        if (Database is not null)
        {
            await Database.DropAsync();
        }
    }

    public Browser NewBrowser() => new(Factory.CreateBrowserClient());

    /// <summary>One signed-in ADMIN shared by the (sequential) tests.</summary>
    public async Task<Browser> AdminAsync()
    {
        await adminGate.WaitAsync();
        try
        {
            admin ??= await Flows.CreateSignedInAdminAsync(this);
            return admin.Browser;
        }
        finally
        {
            adminGate.Release();
        }
    }

    /// <summary>Runs a use case in its own DI scope (its own DbContext/connection), like a separate request.</summary>
    public async Task<TResult> InScopeAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(action);
        await using var scope = Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }
}

public sealed class CatalogApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public TestClock Clock { get; } = new();

    public CapturingEmailSender Emails { get; } = new();

    public FakeMediaStorage Storage { get; } = new();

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
        builder.UseSetting("Catalog:Media:MaxFileSizeBytes", "1000000");
        foreach (var policy in new[] { "login", "verification-send", "verification-guess", "password-reset-request", "password-reset-submit" })
        {
            builder.UseSetting($"RateLimiting:Policies:{policy}:PermitLimit", "100000");
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IProductMediaStorage>();
            services.AddSingleton<IProductMediaStorage>(Storage);
        });
    }
}

/// <summary>Events delivered to the test endpoint after the Catalog transaction committed.</summary>
public sealed class DeliveredEvents
{
    private readonly ConcurrentQueue<object> messages = new();

    public void Add(object message) => messages.Enqueue(message);

    public IReadOnlyList<T> OfType<T>() => messages.OfType<T>().ToList();

    public async Task<T> WaitForAsync<T>(Func<T, bool> match)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            if (OfType<T>().FirstOrDefault(match) is { } found)
            {
                return found;
            }

            if (timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"No matching {typeof(T).Name} was delivered.");
            }

            await Task.Delay(50, CancellationToken.None);
        }
    }
}

/// <summary>Controllable <see cref="IProductMediaStorage"/>: no network, injectable failures.</summary>
public sealed class FakeMediaStorage : IProductMediaStorage
{
    private readonly ConcurrentDictionary<string, StoredObjectInfo> sources = new();
    private readonly ConcurrentDictionary<string, bool> stored = new();
    private int ensureFailures;
    private int deleteFailures;

    public ConcurrentQueue<string> Deleted { get; } = new();

    public void AddSource(string reference, string mimeType = "image/jpeg", long size = 1000) => sources[reference] = new StoredObjectInfo(mimeType, size);

    public void FailNextEnsures(int count) => Interlocked.Exchange(ref ensureFailures, count);

    public void FailNextDeletes(int count) => Interlocked.Exchange(ref deleteFailures, count);

    public Task<StoredObjectInfo> DescribeAsync(string sourceReference, CancellationToken cancellationToken)
    {
        if (sourceReference == "unreachable")
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, "Storage unreachable.");
        }

        return sources.TryGetValue(sourceReference, out var info)
            ? Task.FromResult(info)
            : throw new MediaStorageException(MediaStorageFailure.NotFound, "No such object.");
    }

    public string CreateStorageKey(string sourceReference, Guid mediaId) => $"fake/{sourceReference}/{mediaId:N}";

    public Task EnsureStoredAsync(string storageKey, CancellationToken cancellationToken)
    {
        if (Interlocked.Decrement(ref ensureFailures) >= 0)
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, "Upload failed.");
        }

        stored[storageKey] = true;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        if (Interlocked.Decrement(ref deleteFailures) >= 0)
        {
            throw new MediaStorageException(MediaStorageFailure.Unavailable, "Delete failed.");
        }

        stored.TryRemove(storageKey, out _); // an already-missing object counts as deleted
        Deleted.Enqueue(storageKey);
        return Task.CompletedTask;
    }

    public string GetPublicUrl(string storageKey) => $"https://cdn.test/{storageKey}";
}
