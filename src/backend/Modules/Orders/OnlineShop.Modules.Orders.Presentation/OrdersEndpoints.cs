using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Orders.Presentation;

public static class OrdersEndpoints
{
    /// <summary>Maps the Orders HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapOrdersEndpoints(this IEndpointRouteBuilder api) => api;
}
