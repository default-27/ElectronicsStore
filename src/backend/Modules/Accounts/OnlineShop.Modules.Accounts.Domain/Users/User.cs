using OnlineShop.Modules.Accounts.Domain.Common;

namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>
/// The shared identity of customers and administrators. Holds credentials, verified email,
/// optional unverified phone, account status and the per-account failed-login window.
/// </summary>
public sealed class User
{
    public const int MaxPasswordHashLength = 500;
    private readonly List<UserRole> roles = [];

    private User()
    {
    }

    public Guid Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string EmailNormalized { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public DateTimeOffset? EmailVerifiedAt { get; private set; }

    public string? PhoneE164 { get; private set; }

    public AccountStatus Status { get; private set; }

    public DateTimeOffset? LastEmailChangedAt { get; private set; }

    public DateTimeOffset? LastPhoneChangedAt { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? FailedLoginWindowStartedAt { get; private set; }

    public DateTimeOffset? LoginBlockedUntil { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyCollection<UserRole> Roles => roles;

    public IReadOnlyList<string> RoleCodes => roles.Select(r => Role.CodeOf(r.RoleId)).Order(StringComparer.Ordinal).ToList();

    /// <summary>Creates an email-unverified customer account (FR-AUTH-001/005).</summary>
    public static User Register(Guid id, EmailAddress email, string passwordHash, PersonName name, PhoneNumber? phone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        var user = new User
        {
            Id = id,
            Email = email.Value,
            EmailNormalized = email.Normalized,
            PasswordHash = passwordHash,
            FirstName = name.FirstName,
            LastName = name.LastName,
            PhoneE164 = phone?.E164,
            Status = AccountStatus.PendingEmailVerification,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.roles.Add(new UserRole(id, Role.CustomerId, now));
        return user;
    }

    public bool IsActive => Status == AccountStatus.Active;

    public bool IsAwaitingFirstVerification => Status == AccountStatus.PendingEmailVerification && EmailVerifiedAt is null;

    public bool IsLoginBlocked(DateTimeOffset now) => LoginBlockedUntil is { } until && until > now;

    /// <summary>Counts a failed login in the current window; reaching the limit blocks login until the window ends.</summary>
    public void RecordFailedLogin(FailedLoginPolicy policy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (FailedLoginWindowStartedAt is not { } start || start + policy.Window <= now)
        {
            FailedLoginWindowStartedAt = now;
            FailedLoginCount = 1;
        }
        else
        {
            FailedLoginCount++;
        }

        if (FailedLoginCount >= policy.MaxFailures)
        {
            LoginBlockedUntil = FailedLoginWindowStartedAt.Value + policy.Window;
        }

        UpdatedAt = now;
    }

    /// <summary>Successful login clears the active failure window.</summary>
    public void ClearFailedLogins(DateTimeOffset now)
    {
        if (FailedLoginCount == 0 && FailedLoginWindowStartedAt is null && LoginBlockedUntil is null)
        {
            return;
        }

        FailedLoginCount = 0;
        FailedLoginWindowStartedAt = null;
        LoginBlockedUntil = null;
        UpdatedAt = now;
    }

    /// <summary>First email verification activates the account (FR-EMAIL-003, FR-AUTH-007).</summary>
    public void MarkEmailVerified(DateTimeOffset now)
    {
        if (!IsAwaitingFirstVerification)
        {
            throw new DomainException("email_already_verified", "The email address is already verified.", DomainErrorKind.Conflict);
        }

        EmailVerifiedAt = now;
        Status = AccountStatus.Active;
        UpdatedAt = now;
    }

    /// <summary>
    /// Starts an email change (FR-PASS-007/009): the current email stays until the new one is verified,
    /// and the account cannot log in meanwhile.
    /// </summary>
    public void StartEmailChange(EmailAddress newEmail, TimeSpan cooldown, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(newEmail);
        EnsureActive();

        if (newEmail.Normalized == EmailNormalized)
        {
            throw new DomainException("email_unchanged", "The new email is the same as the current email.", field: "newEmail");
        }

        if (LastEmailChangedAt is { } last && last + cooldown > now)
        {
            throw new DomainException(
                "email_change_cooldown",
                "The email address was changed recently. Try again later.",
                DomainErrorKind.Conflict);
        }

        Status = AccountStatus.PendingEmailVerification;
        UpdatedAt = now;
    }

    public bool HasEmailChangePending => Status == AccountStatus.PendingEmailVerification && EmailVerifiedAt is not null;

    /// <summary>Verification of the new address atomically replaces the email and reactivates the account (FR-PASS-008).</summary>
    public void CompleteEmailChange(EmailAddress newEmail, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(newEmail);
        if (!HasEmailChangePending)
        {
            throw new DomainException("no_email_change_pending", "No email change is pending.", DomainErrorKind.Conflict);
        }

        Email = newEmail.Value;
        EmailNormalized = newEmail.Normalized;
        EmailVerifiedAt = now;
        LastEmailChangedAt = now;
        Status = AccountStatus.Active;
        UpdatedAt = now;
    }

    public void ChangePasswordHash(string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        EnsureNotDeleted();
        PasswordHash = passwordHash;
        UpdatedAt = now;
    }

    public void UpdateName(PersonName name, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);
        EnsureActive();
        FirstName = name.FirstName;
        LastName = name.LastName;
        UpdatedAt = now;
    }

    /// <summary>Adds or replaces the single phone number, subject to the change cooldown (FR-PHONE-003/011/012).</summary>
    public void SetPhone(PhoneNumber phone, TimeSpan cooldown, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phone);
        EnsureActive();

        if (phone.E164 == PhoneE164)
        {
            return;
        }

        if (LastPhoneChangedAt is { } last && last + cooldown > now)
        {
            throw new DomainException(
                "phone_change_cooldown",
                "The phone number was changed recently. Try again later.",
                DomainErrorKind.Conflict);
        }

        PhoneE164 = phone.E164;
        LastPhoneChangedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Removes the phone number (FR-PHONE-010).</summary>
    public void RemovePhone(DateTimeOffset now)
    {
        EnsureActive();
        if (PhoneE164 is null)
        {
            return;
        }

        PhoneE164 = null;
        UpdatedAt = now;
    }

    public bool HasRole(Guid roleId) => roles.Any(r => r.RoleId == roleId);

    /// <returns><c>true</c> when the role was added.</returns>
    public bool GrantRole(Guid roleId, DateTimeOffset now)
    {
        EnsureNotDeleted();
        if (HasRole(roleId))
        {
            return false;
        }

        roles.Add(new UserRole(Id, roleId, now));
        UpdatedAt = now;
        return true;
    }

    /// <returns><c>true</c> when the role was removed.</returns>
    public bool RevokeRole(Guid roleId, DateTimeOffset now)
    {
        var removed = roles.RemoveAll(r => r.RoleId == roleId) > 0;
        if (removed)
        {
            UpdatedAt = now;
        }

        return removed;
    }

    /// <summary>Administrative deactivation (FR-AUTH-008). Sessions must be revoked by the caller.</summary>
    public void Suspend(DateTimeOffset now)
    {
        EnsureNotDeleted();
        if (Status == AccountStatus.Suspended)
        {
            return;
        }

        if (Status != AccountStatus.Active)
        {
            throw new DomainException("account_not_active", "Only active accounts can be suspended.", DomainErrorKind.Conflict);
        }

        Status = AccountStatus.Suspended;
        UpdatedAt = now;
    }

    public void Reactivate(DateTimeOffset now)
    {
        if (Status != AccountStatus.Suspended)
        {
            throw new DomainException("account_not_suspended", "Only suspended accounts can be reactivated.", DomainErrorKind.Conflict);
        }

        Status = EmailVerifiedAt is null ? AccountStatus.PendingEmailVerification : AccountStatus.Active;
        UpdatedAt = now;
    }

    /// <summary>
    /// Account deletion (FR-ACCOUNT-DEL-003): keeps the row and its Id, replaces personal data with
    /// non-personal, non-routable values and removes roles. Sessions, challenges and addresses are
    /// revoked/removed by the caller in the same transaction.
    /// </summary>
    public void Anonymize(string unusablePasswordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unusablePasswordHash);
        EnsureNotDeleted();

        Email = $"deleted-{Id:N}@deleted.invalid";
        EmailNormalized = Email;
        PasswordHash = unusablePasswordHash;
        FirstName = "Deleted";
        LastName = "User";
        PhoneE164 = null;
        Status = AccountStatus.Deleted;
        FailedLoginCount = 0;
        FailedLoginWindowStartedAt = null;
        LoginBlockedUntil = null;
        roles.Clear();
        DeletedAt = now;
        UpdatedAt = now;
    }

    private void EnsureActive()
    {
        if (Status != AccountStatus.Active)
        {
            throw new DomainException("account_not_active", "The account is not active.", DomainErrorKind.Conflict);
        }
    }

    private void EnsureNotDeleted()
    {
        if (Status == AccountStatus.Deleted)
        {
            throw new DomainException("account_deleted", "The account has been deleted.", DomainErrorKind.Conflict);
        }
    }
}
