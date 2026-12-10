using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Checkout.Presentation;

namespace OnlineShop.Modules.Checkout.Infrastructure;

/// <summary>
/// Composition entry point for the Checkout module. Its feature phase registers the module's
/// DbContext (schema "checkout"), use cases, adapters and consumers here.
/// </summary>
public sealed class CheckoutModule : IModule
{
    public string Name => "Checkout";

    public string Schema => "checkout";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapCheckoutEndpoints();
}
