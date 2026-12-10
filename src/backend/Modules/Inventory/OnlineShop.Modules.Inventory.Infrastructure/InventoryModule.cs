using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Inventory.Presentation;

namespace OnlineShop.Modules.Inventory.Infrastructure;

/// <summary>
/// Composition entry point for the Inventory module. Its feature phase registers the module's
/// DbContext (schema "inventory"), use cases, adapters and consumers here.
/// </summary>
public sealed class InventoryModule : IModule
{
    public string Name => "Inventory";

    public string Schema => "inventory";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapInventoryEndpoints();
}
