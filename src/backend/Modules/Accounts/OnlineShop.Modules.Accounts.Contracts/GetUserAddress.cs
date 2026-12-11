namespace OnlineShop.Modules.Accounts.Contracts;

/// <summary>
/// Request: an ownership-checked snapshot of a customer's address (used by Checkout/Orders).
/// Responds with <see cref="UserAddressFound"/> or <see cref="UserAddressNotFound"/>; an address
/// belonging to another user is reported as not found.
/// </summary>
public sealed record GetUserAddress(Guid UserId, Guid AddressId);

public sealed record UserAddressFound(Guid UserId, UserAddressSnapshot Address);

public sealed record UserAddressNotFound(Guid UserId, Guid AddressId);

public sealed record UserAddressSnapshot(
    Guid AddressId,
    string? Label,
    string RecipientName,
    string? ContactPhoneE164,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string? Region,
    string? PostalCode,
    string CountryCode);
