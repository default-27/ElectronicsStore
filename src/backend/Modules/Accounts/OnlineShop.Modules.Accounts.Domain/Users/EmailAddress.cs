using OnlineShop.Modules.Accounts.Domain.Common;

namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>An email address: <see cref="Value"/> is the trimmed display form, <see cref="Normalized"/> the canonical lower-case form.</summary>
public sealed record EmailAddress
{
    public const int MaxLength = 320;

    private EmailAddress(string value)
    {
        Value = value;
        Normalized = Normalize(value);
    }

    public string Value { get; }

    public string Normalized { get; }

    public static string Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().ToLowerInvariant();
    }

    public static EmailAddress Create(string? email, string field = "email")
    {
        var value = email?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            throw new DomainException("email_required", "Email is required.", field: field);
        }

        if (value.Length > MaxLength)
        {
            throw new DomainException("email_too_long", $"Email must be at most {MaxLength} characters.", field: field);
        }

        var at = value.IndexOf('@', StringComparison.Ordinal);
        var valid = at > 0
            && at == value.LastIndexOf('@')
            && at < value.Length - 1
            && !value.Any(char.IsWhiteSpace)
            && value[(at + 1)..].Contains('.', StringComparison.Ordinal)
            && !value.EndsWith('.');
        if (!valid)
        {
            throw new DomainException("email_invalid", "Email is not a valid address.", field: field);
        }

        return new EmailAddress(value);
    }

    public override string ToString() => Value;
}
