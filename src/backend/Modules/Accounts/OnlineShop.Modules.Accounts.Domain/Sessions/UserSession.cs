using System.Net;

namespace OnlineShop.Modules.Accounts.Domain.Sessions;

/// <summary>
/// One long-lived, database-backed session per device/login. Its expiry is fixed at creation
/// (never sliding). Only a hash of the session secret is stored.
/// </summary>
public sealed class UserSession
{
    public const int MaxDeviceNameLength = 160;
    public const int MaxUserAgentLength = 500;

    private UserSession() {  }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string SecretHash { get; private set; } = string.Empty;

    public string? DeviceName { get; private set; }

    public string? UserAgent { get; private set; }

    public IPAddress? IpAddress { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokeReason { get; private set; }

    public static UserSession Start(
        Guid id,
        Guid userId,
        string secretHash,
        string? deviceName,
        string? userAgent,
        IPAddress? ipAddress,
        TimeSpan lifetime,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretHash);

        return new UserSession
        {
            Id = id,
            UserId = userId,
            SecretHash = secretHash,
            DeviceName = Truncate(deviceName, MaxDeviceNameLength),
            UserAgent = Truncate(userAgent, MaxUserAgentLength),
            IpAddress = ipAddress,
            CreatedAt = now,
            LastUsedAt = now,
            ExpiresAt = now + lifetime,
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    /// <summary>Records a refresh. Does not extend <see cref="ExpiresAt"/>.</summary>
    public void MarkUsed(DateTimeOffset now) => LastUsedAt = now;

    /// <summary>Revokes the session; revoking an already revoked session keeps the original reason.</summary>
    public void Revoke(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokeReason = reason;
    }

    private static string? Truncate(string? value, int max)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }
}

/// <summary>Values stored in <c>user_sessions.revoke_reason</c>.</summary>
public static class SessionRevokeReasons
{
    public const string Logout           = "LOGOUT";
    public const string LogoutAll        = "LOGOUT_ALL";
    public const string RevokedByUser    = "REVOKED_BY_USER";
    public const string PasswordChanged  = "PASSWORD_CHANGED";
    public const string PasswordReset    = "PASSWORD_RESET";
    public const string EmailChange      = "EMAIL_CHANGE";
    public const string AccountDeleted   = "ACCOUNT_DELETED";
    public const string AccountSuspended = "ACCOUNT_SUSPENDED";
    public const string RoleChanged      = "ROLE_CHANGED";
}
