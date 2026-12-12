namespace OnlineShop.Modules.Catalog.Domain.Common;

public enum DomainErrorKind
{
    /// <summary>The input breaks a value rule (format, length, required, range).</summary>
    Validation = 1,

    /// <summary>The input is valid but the current state forbids the change (lifecycle, status).</summary>
    Conflict = 2,
}

/// <summary>A Catalog invariant was violated. <see cref="Code"/> is stable and safe to return to clients.</summary>
public sealed class DomainException : Exception
{
    public DomainException(string code, string message, DomainErrorKind kind = DomainErrorKind.Validation, string? field = null)
        : base(message)
    {
        Code = code;
        Kind = kind;
        Field = field;
    }

    public DomainException()
        : this("domain_error", "Domain rule violated.")
    {
    }

    public DomainException(string message)
        : this("domain_error", message)
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "domain_error";
    }

    public string Code { get; }

    public DomainErrorKind Kind { get; }

    /// <summary>Request field the error refers to, when there is one.</summary>
    public string? Field { get; }
}
