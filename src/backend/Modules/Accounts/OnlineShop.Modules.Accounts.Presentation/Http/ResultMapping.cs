using Microsoft.AspNetCore.Http;
using OnlineShop.Modules.Accounts.Application.Common;

namespace OnlineShop.Modules.Accounts.Presentation.Http;

/// <summary>Maps use-case errors to RFC 9457 Problem Details with a stable <c>code</c> extension.</summary>
internal static class ResultMapping
{
    public static IResult ToProblem(this UseCaseError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };

        if (error.Kind == ErrorKind.Validation)
        {
            var errors = new Dictionary<string, string[]> { [error.Field ?? "request"] = [error.Message] };
            return TypedResults.ValidationProblem(errors, detail: error.Message, extensions: extensions);
        }

        var status = error.Kind switch
        {
            ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };
        return TypedResults.Problem(statusCode: status, detail: error.Message, extensions: extensions);
    }

    public static IResult ToHttp(this Result result, Func<IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess ? onSuccess() : result.Error!.ToProblem();
    }

    public static IResult ToHttp<T>(this Result<T> result, Func<T, IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);
        return result.IsSuccess ? onSuccess(result.Value) : result.Error!.ToProblem();
    }
}
