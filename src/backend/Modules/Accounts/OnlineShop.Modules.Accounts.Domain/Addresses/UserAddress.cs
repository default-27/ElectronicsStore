using OnlineShop.Modules.Accounts.Domain.Common;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Domain.Addresses;

/// <summary>Validated address fields shared by create and update.</summary>
public sealed record AddressDetails
{
    private AddressDetails()
    {
    }

    public string? Label { get; private init; }

    public string RecipientName { get; private init; } = string.Empty;

    public string? ContactPhoneE164 { get; private init; }

    public string AddressLine1 { get; private init; } = string.Empty;

    public string? AddressLine2 { get; private init; }

    public string City { get; private init; } = string.Empty;

    public string? Region { get; private init; }

    public string? PostalCode { get; private init; }

    public string CountryCode { get; private init; } = string.Empty;

    public static AddressDetails Create(
        string? label,
        string? recipientName,
        string? contactPhone,
        string? addressLine1,
        string? addressLine2,
        string? city,
        string? region,
        string? postalCode,
        string? countryCode)
    {
        var country = countryCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (country.Length != 2 || !country.All(char.IsAsciiLetterUpper))
        {
            throw new DomainException("country_code_invalid", "Country must be a two-letter ISO 3166-1 code.", field: "countryCode");
        }

        return new AddressDetails
        {
            Label = Optional(label, 50, "label", "Label"),
            RecipientName = Required(recipientName, 160, "recipientName", "Recipient name"),
            ContactPhoneE164 = string.IsNullOrWhiteSpace(contactPhone) ? null : PhoneNumber.Create(contactPhone, "contactPhone").E164,
            AddressLine1 = Required(addressLine1, 200, "addressLine1", "Address line 1"),
            AddressLine2 = Optional(addressLine2, 200, "addressLine2", "Address line 2"),
            City = Required(city, 100, "city", "City"),
            Region = Optional(region, 100, "region", "Region"),
            PostalCode = Optional(postalCode, 30, "postalCode", "Postal code"),
            CountryCode = country,
        };
    }

    private static string Required(string? value, int max, string field, string label) =>
        Optional(value, max, field, label)
        ?? throw new DomainException($"{field}_required", $"{label} is required.", field: field);

    private static string? Optional(string? value, int max, string field, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > max)
        {
            throw new DomainException($"{field}_too_long", $"{label} must be at most {max} characters.", field: field);
        }

        return trimmed;
    }
}

/// <summary>A customer's saved address. Orders copy a snapshot, so later edits never change history.</summary>
public sealed class UserAddress
{
    private UserAddress()
    {
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string? Label { get; private set; }

    public string RecipientName { get; private set; } = string.Empty;

    public string? ContactPhoneE164 { get; private set; }

    public string AddressLine1 { get; private set; } = string.Empty;

    public string? AddressLine2 { get; private set; }

    public string City { get; private set; } = string.Empty;

    public string? Region { get; private set; }

    public string? PostalCode { get; private set; }

    public string CountryCode { get; private set; } = string.Empty;

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserAddress Create(Guid id, Guid userId, AddressDetails details, bool isDefault, DateTimeOffset now)
    {
        var address = new UserAddress { Id = id, UserId = userId, IsDefault = isDefault, CreatedAt = now };
        address.Update(details, now);
        return address;
    }

    public void Update(AddressDetails details, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);
        Label = details.Label;
        RecipientName = details.RecipientName;
        ContactPhoneE164 = details.ContactPhoneE164;
        AddressLine1 = details.AddressLine1;
        AddressLine2 = details.AddressLine2;
        City = details.City;
        Region = details.Region;
        PostalCode = details.PostalCode;
        CountryCode = details.CountryCode;
        UpdatedAt = now;
    }

    public void MakeDefault(DateTimeOffset now)
    {
        IsDefault = true;
        UpdatedAt = now;
    }
}
