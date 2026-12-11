using OnlineShop.Modules.Accounts.Domain.Common;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.UnitTests;

public sealed class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly FailedLoginPolicy Policy = new(5, TimeSpan.FromMinutes(15));

    private static User NewUser(string? phone = null) => User.Register(
        Guid.CreateVersion7(),
        EmailAddress.Create("jane@example.com"),
        "hash",
        PersonName.Create("Jane", "Doe"),
        phone is null ? null : PhoneNumber.Create(phone),
        Now);

    private static User ActiveUser()
    {
        var user = NewUser();
        user.MarkEmailVerified(Now);
        return user;
    }

    [Fact] // FR-AUTH-001, FR-AUTH-005, FR-AUTH-006
    public void New_accounts_are_email_unverified_customers_that_cannot_sign_in()
    {
        var user = NewUser();

        Assert.Equal(AccountStatus.PendingEmailVerification, user.Status);
        Assert.Null(user.EmailVerifiedAt);
        Assert.False(user.IsActive);
        Assert.Equal([Role.CustomerCode], user.RoleCodes);
    }

    [Fact] // FR-AUTH-002B
    public void Phone_is_optional_at_registration()
    {
        Assert.Null(NewUser().PhoneE164);
        Assert.Equal("+14155552671", NewUser("+1 415 555 2671").PhoneE164);
    }

    [Fact] // FR-AUTH-007, FR-EMAIL-003
    public void Verifying_the_email_activates_the_account_once()
    {
        var user = NewUser();
        user.MarkEmailVerified(Now);

        Assert.True(user.IsActive);
        Assert.Equal(Now, user.EmailVerifiedAt);
        Assert.Throws<DomainException>(() => user.MarkEmailVerified(Now));
    }

    [Fact] // FR-AUTH-022: five failures within 15 minutes block until the window ends
    public void Five_failed_logins_in_the_window_block_login_until_the_window_ends()
    {
        var user = ActiveUser();
        for (var i = 0; i < 4; i++)
        {
            user.RecordFailedLogin(Policy, Now.AddMinutes(i));
        }

        Assert.False(user.IsLoginBlocked(Now.AddMinutes(4)));
        user.RecordFailedLogin(Policy, Now.AddMinutes(4));

        Assert.Equal(5, user.FailedLoginCount);
        Assert.True(user.IsLoginBlocked(Now.AddMinutes(14)));
        Assert.False(user.IsLoginBlocked(Now.AddMinutes(15)));
    }

    [Fact]
    public void A_failure_after_the_window_starts_a_new_window()
    {
        var user = ActiveUser();
        user.RecordFailedLogin(Policy, Now);
        user.RecordFailedLogin(Policy, Now.AddMinutes(1));
        user.RecordFailedLogin(Policy, Now.AddMinutes(16));

        Assert.Equal(1, user.FailedLoginCount);
        Assert.Equal(Now.AddMinutes(16), user.FailedLoginWindowStartedAt);
    }

    [Fact] // FR-AUTH-022: success clears the active window
    public void Successful_login_clears_the_failure_window()
    {
        var user = ActiveUser();
        user.RecordFailedLogin(Policy, Now);
        user.ClearFailedLogins(Now);

        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.FailedLoginWindowStartedAt);
        Assert.Null(user.LoginBlockedUntil);
    }

    [Fact] // FR-PASS-007, FR-PASS-008, FR-PASS-009
    public void Email_change_keeps_the_old_email_until_verified_and_respects_the_cooldown()
    {
        var user = ActiveUser();
        var newEmail = EmailAddress.Create("new@example.com");

        user.StartEmailChange(newEmail, TimeSpan.FromHours(24), Now);
        Assert.Equal("jane@example.com", user.EmailNormalized);
        Assert.True(user.HasEmailChangePending);
        Assert.False(user.IsActive);

        user.CompleteEmailChange(newEmail, Now.AddMinutes(5));
        Assert.Equal("new@example.com", user.EmailNormalized);
        Assert.True(user.IsActive);

        var cooldown = Assert.Throws<DomainException>(() =>
            user.StartEmailChange(EmailAddress.Create("third@example.com"), TimeSpan.FromHours(24), Now.AddHours(23)));
        Assert.Equal("email_change_cooldown", cooldown.Code);
        Assert.Equal(DomainErrorKind.Conflict, cooldown.Kind);

        user.StartEmailChange(EmailAddress.Create("third@example.com"), TimeSpan.FromHours(24), Now.AddHours(25));
        Assert.True(user.HasEmailChangePending);
    }

    [Fact] // FR-PHONE-003, FR-PHONE-011, FR-PHONE-012, FR-PHONE-010
    public void Phone_can_be_added_then_replaced_only_after_the_cooldown_and_removed()
    {
        var user = ActiveUser();
        user.SetPhone(PhoneNumber.Create("+14155552671"), TimeSpan.FromHours(24), Now);
        Assert.Equal("+14155552671", user.PhoneE164);

        Assert.Equal("phone_change_cooldown", Assert.Throws<DomainException>(() =>
            user.SetPhone(PhoneNumber.Create("+14155550000"), TimeSpan.FromHours(24), Now.AddHours(1))).Code);

        user.SetPhone(PhoneNumber.Create("+14155550000"), TimeSpan.FromHours(24), Now.AddHours(24));
        Assert.Equal("+14155550000", user.PhoneE164);

        user.RemovePhone(Now.AddHours(25));
        Assert.Null(user.PhoneE164);
    }

    [Fact] // FR-AUTH-008
    public void Suspended_accounts_are_not_active_until_reactivated()
    {
        var user = ActiveUser();
        user.Suspend(Now);
        Assert.False(user.IsActive);

        user.Reactivate(Now);
        Assert.True(user.IsActive);
    }

    [Fact] // FR-ACCOUNT-DEL-001, FR-ACCOUNT-DEL-003
    public void Anonymization_keeps_the_id_and_replaces_personal_data()
    {
        var user = NewUser("+14155552671");
        user.MarkEmailVerified(Now);
        user.GrantRole(Role.AdminId, Now);
        var id = user.Id;

        user.Anonymize("disabled$x", Now);

        Assert.Equal(id, user.Id);
        Assert.Equal(AccountStatus.Deleted, user.Status);
        Assert.DoesNotContain("jane", user.Email, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("@deleted.invalid", user.Email, StringComparison.Ordinal);
        Assert.Equal("Deleted", user.FirstName);
        Assert.Null(user.PhoneE164);
        Assert.Empty(user.Roles);
        Assert.Equal(Now, user.DeletedAt);
        Assert.Throws<DomainException>(() => user.Anonymize("disabled$y", Now));
    }

    [Fact]
    public void Roles_can_be_granted_and_revoked_once()
    {
        var user = ActiveUser();
        Assert.True(user.GrantRole(Role.AdminId, Now));
        Assert.False(user.GrantRole(Role.AdminId, Now));
        Assert.Equal([Role.AdminCode, Role.CustomerCode], user.RoleCodes);
        Assert.True(user.RevokeRole(Role.AdminId, Now));
        Assert.False(user.RevokeRole(Role.AdminId, Now));
    }
}
