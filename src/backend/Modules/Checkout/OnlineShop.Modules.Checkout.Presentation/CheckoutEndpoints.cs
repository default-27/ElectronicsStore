using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Checkout.Presentation;

public static class CheckoutEndpoints
{
    /// <summary>Maps the Checkout HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapCheckoutEndpoints(this IEndpointRouteBuilder api) => api;
}
