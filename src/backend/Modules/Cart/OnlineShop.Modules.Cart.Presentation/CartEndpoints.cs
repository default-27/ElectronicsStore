using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Cart.Presentation;

public static class CartEndpoints
{
    /// <summary>Maps the Cart HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapCartEndpoints(this IEndpointRouteBuilder api) => api;
}
