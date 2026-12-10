using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Orders.Presentation;

namespace OnlineShop.Modules.Orders.Infrastructure;

/// <summary>
/// Composition entry point for the Orders module. Its feature phase registers the module's
/// DbContext (schema "orders"), use cases, adapters and consumers here.
/// </summary>
public sealed class OrdersModule : IModule
{
    public string Name => "Orders";

    public string Schema => "orders";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapOrdersEndpoints();
}
