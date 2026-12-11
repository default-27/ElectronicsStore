using OnlineShop.Modules.Accounts.Domain.Common;

namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>Required first and last name (FR-AUTH-002A), trimmed, at most 100 characters each.</summary>
public sealed record PersonName
{
    public const int MaxLength = 100;

    private PersonName(string firstName, string lastName)
    {
        FirstName = firstName;
        LastName = lastName;
    }

    public string FirstName { get; }

    public string LastName { get; }

    public static PersonName Create(string? firstName, string? lastName) =>
        new(Part(firstName, "firstName", "First name"), Part(lastName, "lastName", "Last name"));

    private static string Part(string? value, string field, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException($"{field}_required", $"{label} is required.", field: field);
        }

        if (trimmed.Length > MaxLength)
        {
            throw new DomainException($"{field}_too_long", $"{label} must be at most {MaxLength} characters.", field: field);
        }

        return trimmed;
    }
}
