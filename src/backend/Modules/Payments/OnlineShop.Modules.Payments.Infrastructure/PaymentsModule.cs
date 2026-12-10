using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Payments.Presentation;

namespace OnlineShop.Modules.Payments.Infrastructure;

/// <summary>
/// Composition entry point for the Payments module. Its feature phase registers the module's
/// DbContext (schema "payments"), use cases, adapters and consumers here.
/// </summary>
public sealed class PaymentsModule : IModule
{
    public string Name => "Payments";

    public string Schema => "payments";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapPaymentsEndpoints();
}
