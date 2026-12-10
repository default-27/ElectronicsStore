using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Catalog.Presentation;

public static class CatalogEndpoints
{
    /// <summary>Maps the Catalog HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder api) => api;
}
