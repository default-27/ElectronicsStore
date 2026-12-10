using MassTransit;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Reviews.Presentation;

namespace OnlineShop.Modules.Reviews.Infrastructure;

/// <summary>
/// Composition entry point for the Reviews module. Its feature phase registers the module's
/// DbContext (schema "reviews"), use cases, adapters and consumers here.
/// </summary>
public sealed class ReviewsModule : IModule
{
    public string Name => "Reviews";

    public string Schema => "reviews";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void ConfigureMessaging(IBusRegistrationConfigurator bus)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder api) => api.MapReviewsEndpoints();
}
