using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Payments.Presentation;

public static class PaymentsEndpoints
{
    /// <summary>Maps the Payments HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapPaymentsEndpoints(this IEndpointRouteBuilder api) => api;
}
