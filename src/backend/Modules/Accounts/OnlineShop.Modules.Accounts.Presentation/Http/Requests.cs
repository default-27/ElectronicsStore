namespace OnlineShop.Modules.Accounts.Presentation.Http;

public sealed record RegisterRequest(string? Email, string? Password, string? FirstName, string? LastName, string? Phone);
public sealed record VerifyEmailRequest(string? Email, string? Code);
public sealed record EmailRequest(string? Email);
public sealed record LoginRequest(string? Email, string? Password, string? DeviceName);
public sealed record ResetPasswordRequest(string? Email, string? Token, string? NewPassword);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
public sealed record ChangeEmailRequest(string? NewEmail, string? CurrentPassword);
public sealed record ConfirmEmailChangeRequest(string? CurrentEmail, string? Code);
public sealed record UpdateProfileRequest(string? FirstName, string? LastName);
public sealed record PhoneRequest(string? Phone);
public sealed record DeleteAccountRequest(string? CurrentPassword);

public sealed record AddressRequest(
    string? Label,
    string? RecipientName,
    string? ContactPhone,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? Region,
    string? PostalCode,
    string? CountryCode,
    bool IsDefault);

public sealed record CsrfTokenResponse(string Token);
public sealed record SignedInResponse(Guid UserId, IReadOnlyList<string> Roles, DateTimeOffset AccessExpiresAt);