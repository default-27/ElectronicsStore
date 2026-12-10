using Microsoft.AspNetCore.Routing;

namespace OnlineShop.Modules.Reviews.Presentation;

public static class ReviewsEndpoints
{
    /// <summary>Maps the Reviews HTTP API. Endpoints are added by the phase that implements the module.</summary>
    public static IEndpointRouteBuilder MapReviewsEndpoints(this IEndpointRouteBuilder api) => api;
}
