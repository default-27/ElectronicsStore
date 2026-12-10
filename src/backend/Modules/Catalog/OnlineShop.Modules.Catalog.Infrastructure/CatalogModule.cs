using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Catalog.Presentation;

namespace OnlineShop.Modules.Catalog.Infrastructure;

/// <summary>
/// Composition entry point for the Catalog module. Its feature phase registers the module's
/// DbContext (schema "catalog"), use cases, adapters and consumers here.
/// </summary>
public sealed class CatalogModule : IModule
{
    public string Name => "Catalog";

    public string Schema => "catalog";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapCatalogEndpoints();
}
