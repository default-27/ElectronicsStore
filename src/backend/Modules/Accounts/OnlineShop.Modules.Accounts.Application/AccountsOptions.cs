using System.ComponentModel.DataAnnotations;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Application;

/// <summary>Accounts configuration (section <c>Accounts</c>). Values are the approved initial defaults.</summary>
public sealed class AccountsOptions
{
    public const string SectionName = "Accounts";

    /// <summary>Short-lived credential lifetime (~30 minutes, never sliding).</summary>
    public TimeSpan AccessSessionLifetime { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Long-lived DB device session lifetime (30 days, fixed).</summary>
    public TimeSpan DeviceSessionLifetime { get; set; } = TimeSpan.FromDays(30);

    public TimeSpan EmailVerificationCodeLifetime { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan EmailChangeCodeLifetime { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan PasswordResetTokenLifetime { get; set; } = TimeSpan.FromMinutes(30);

    [Range(1, 20)]
    public int ChallengeMaxAttempts { get; set; } = 5;

    public TimeSpan EmailChangeCooldown { get; set; } = TimeSpan.FromHours(24);

    public TimeSpan PhoneChangeCooldown { get; set; } = TimeSpan.FromHours(24);

    [Range(1, 100)]
    public int FailedLoginLimit { get; set; } = 5;

    public TimeSpan FailedLoginWindow { get; set; } = TimeSpan.FromMinutes(15);

    [Range(8, 64)]
    public int MinPasswordLength { get; set; } = 8;

    /// <summary>Secret key for HMAC of verification codes/tokens. Set in User Secrets; at least 32 characters.</summary>
    [Required(ErrorMessage = "Accounts:ChallengeHmacKey is not configured. Set it with .NET User Secrets.")]
    [MinLength(32, ErrorMessage = "Accounts:ChallengeHmacKey must be at least 32 characters.")]
    public string ChallengeHmacKey { get; set; } = string.Empty;

    public FailedLoginPolicy FailedLoginPolicy => new(FailedLoginLimit, FailedLoginWindow);
}
