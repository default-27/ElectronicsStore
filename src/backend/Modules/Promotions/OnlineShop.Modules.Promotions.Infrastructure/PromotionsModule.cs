using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Promotions.Presentation;

namespace OnlineShop.Modules.Promotions.Infrastructure;

/// <summary>
/// Composition entry point for the Promotions module. Its feature phase registers the module's
/// DbContext (schema "promotions"), use cases, adapters and consumers here.
/// </summary>
public sealed class PromotionsModule : IModule
{
    public string Name => "Promotions";

    public string Schema => "promotions";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapPromotionsEndpoints();
}
