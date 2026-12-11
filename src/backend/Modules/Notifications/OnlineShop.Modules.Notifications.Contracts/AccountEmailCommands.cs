namespace OnlineShop.Modules.Notifications.Contracts;

// Essential account/security emails requested by Accounts. They carry the one-time code or
// token because Notifications must put it in the email; Notifications never logs or stores it.
// NotificationId is a stable identifier for duplicate suppression.

/// <summary>Command: email a new account's verification code (FR-EMAIL-001/002/007).</summary>
public sealed record SendEmailVerificationEmail(
    Guid NotificationId,
    Guid UserId,
    string RecipientEmail,
    string RecipientFirstName,
    string VerificationCode,
    DateTimeOffset ExpiresAt);

/// <summary>Command: email a verification code to the requested new address (FR-PASS-008).</summary>
public sealed record SendEmailChangeVerificationEmail(
    Guid NotificationId,
    Guid UserId,
    string RecipientEmail,
    string RecipientFirstName,
    string VerificationCode,
    DateTimeOffset ExpiresAt);

/// <summary>Command: email a single-use password reset token (FR-PASS-003).</summary>
public sealed record SendPasswordResetEmail(
    Guid NotificationId,
    Guid UserId,
    string RecipientEmail,
    string RecipientFirstName,
    string ResetToken,
    DateTimeOffset ExpiresAt);
