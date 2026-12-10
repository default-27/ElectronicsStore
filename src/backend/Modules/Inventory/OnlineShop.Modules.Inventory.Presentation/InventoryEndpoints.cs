using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Inventory.Presentation;

public static class InventoryEndpoints
{
    /// <summary>Maps the Inventory HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder api) => api;
}
