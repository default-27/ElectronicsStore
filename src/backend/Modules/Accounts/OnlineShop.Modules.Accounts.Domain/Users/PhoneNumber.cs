using OnlineShop.Modules.Accounts.Domain.Common;

namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>
/// An international phone number normalized to E.164 (<c>+</c> followed by 8–15 digits, first digit 1–9).
/// Spaces, dashes, dots and brackets are removed. Country-specific numbering rules are not checked.
/// Phone numbers are unverified contact details only.
/// </summary>
public sealed record PhoneNumber
{
    public const int MaxLength = 16;
    private const int MinDigits = 8;
    private const int MaxDigits = 15;

    private PhoneNumber(string e164) => E164 = e164;

    public string E164 { get; }

    public static PhoneNumber Create(string? input, string field = "phone")
    {
        var raw = input?.Trim() ?? string.Empty;
        if (raw.Length == 0)
        {
            throw new DomainException("phone_required", "Phone number is required.", field: field);
        }

        var cleaned = new string(raw.Where(c => c is not (' ' or '-' or '.' or '(' or ')')).ToArray());
        var digits = cleaned.StartsWith('+') ? cleaned[1..] : null;
        var valid = digits is not null
            && digits.Length is >= MinDigits and <= MaxDigits
            && digits.All(char.IsAsciiDigit)
            && digits[0] != '0';
        if (!valid)
        {
            throw new DomainException(
                "phone_invalid",
                "Phone number must be in international format, for example +14155552671.",
                field: field);
        }

        return new PhoneNumber("+" + digits);
    }

    public override string ToString() => E164;
}
