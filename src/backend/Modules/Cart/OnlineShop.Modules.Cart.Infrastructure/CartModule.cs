using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Cart.Presentation;

namespace OnlineShop.Modules.Cart.Infrastructure;

/// <summary>
/// Composition entry point for the Cart module. Its feature phase registers the module's
/// DbContext (schema "cart"), use cases, adapters and consumers here.
/// </summary>
public sealed class CartModule : IModule
{
    public string Name => "Cart";

    public string Schema => "cart";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapCartEndpoints();
}
