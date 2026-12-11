namespace OnlineShop.Modules.Accounts.Application.Common;

public enum ErrorKind
{
    Validation = 1,
    Unauthorized = 2,
    Forbidden = 3,
    NotFound = 4,
    Conflict = 5,
}

/// <summary>An expected use-case failure. <see cref="Code"/> is stable and safe to return to clients.</summary>
public sealed record UseCaseError(string Code, string Message, ErrorKind Kind, string? Field = null);

public class Result
{
    protected Result(UseCaseError? error) => Error = error;

    public UseCaseError? Error { get; }

    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(UseCaseError error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    public static implicit operator Result(UseCaseError error) => Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? value;

    private Result(T value)
        : base(null) => this.value = value;

    private Result(UseCaseError error)
        : base(error)
    {
    }

    public T Value => IsSuccess ? value! : throw new InvalidOperationException("A failed result has no value.");

    public static implicit operator Result<T>(T value) => new(value);

    public static implicit operator Result<T>(UseCaseError error) => new(error);
}
