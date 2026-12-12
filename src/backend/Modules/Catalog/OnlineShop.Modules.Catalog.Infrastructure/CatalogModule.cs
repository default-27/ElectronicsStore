using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OnlineShop.BuildingBlocks.Infrastructure.Configuration;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;
using OnlineShop.Modules.Catalog.Application;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Infrastructure.Availability;
using OnlineShop.Modules.Catalog.Infrastructure.Media;
using OnlineShop.Modules.Catalog.Infrastructure.Messaging;
using OnlineShop.Modules.Catalog.Infrastructure.Persistence;
using OnlineShop.Modules.Catalog.Infrastructure.Persistence.Repositories;
using OnlineShop.Modules.Catalog.Infrastructure.Seeding;
using OnlineShop.Modules.Catalog.Presentation;

namespace OnlineShop.Modules.Catalog.Infrastructure;

/// <summary>Composition entry point for the Catalog module (schema "catalog").</summary>
public sealed class CatalogModule : IModule
{
    /// <summary>Bound on a single media storage call (no call ever runs inside a DB transaction).</summary>
    public static readonly TimeSpan MediaStorageTimeout = TimeSpan.FromSeconds(5);

    public string Name => "Catalog";

    public string Schema => CatalogDbContext.Schema;

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<CatalogDbContext>(Schema);

        services.AddValidatedOptions<CatalogOptions>(CatalogOptions.SectionName)
            .Validate(o => o.Media.AllowedMimeTypes.Count > 0, "Catalog:Media:AllowedMimeTypes must list at least one MIME type.");
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<CatalogOptions>>().Value);
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ICategoryHierarchyLock, CategoryHierarchyLock>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IVariantRepository, VariantRepository>();
        services.AddScoped<IMediaRepository, MediaRepository>();
        services.AddScoped<ICatalogQueries, CatalogQueries>();
        services.AddScoped<ICatalogUnitOfWork, CatalogUnitOfWork>();
        services.AddScoped<ICatalogMessagePublisher, OutboxMessagePublisher>();
        services.AddSingleton<IVariantAvailabilityReader, UnknownVariantAvailabilityReader>();

        services.AddHttpClient<IProductMediaStorage, UnsplashMediaStorage>(client =>
        {
            client.BaseAddress = new Uri(UnsplashMediaStorage.CdnBaseAddress);
            client.Timeout = MediaStorageTimeout;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OnlineShopCatalog/1.0");
        });

        foreach (var useCase in CatalogApplicationServices.UseCaseTypes)
        {
            services.AddScoped(useCase);
        }

        services.AddAntiforgery();
        services.AddHostedService<CatalogDemoSeeder>();
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
        ArgumentNullException.ThrowIfNull(bus);

        // Bus Outbox: variant lifecycle events are stored in the same transaction as the Catalog change
        // and delivered after commit.
        bus.AddEntityFrameworkOutbox<CatalogDbContext>(outbox =>
        {
            outbox.UsePostgres();
            outbox.UseBusOutbox();
        });

        bus.AddConsumer<GetVariantPurchaseSnapshotsConsumer>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapCatalogEndpoints();
}
