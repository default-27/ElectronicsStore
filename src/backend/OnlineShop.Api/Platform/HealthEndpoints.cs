using OnlineShop.BuildingBlocks.Infrastructure.Persistence;

namespace OnlineShop.Api.Platform;

public static class HealthEndpoints
{
    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";

    /// <summary>
    /// <c>/health/live</c>: the process is up (runs no checks).
    /// <c>/health/ready</c>: PostgreSQL and the MassTransit bus are reachable.
    /// </summary>
    public static IEndpointRouteBuilder MapPlatformHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks(LivePath, new() { Predicate = _ => false });
        endpoints.MapHealthChecks(ReadyPath, new()
        {
            Predicate = registration => registration.Tags.Contains(PersistenceExtensions.ReadyTag),
        });

        return endpoints;
    }
}
