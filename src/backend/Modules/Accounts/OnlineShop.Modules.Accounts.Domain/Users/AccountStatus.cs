namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>Stored as the upper-case codes in <see cref="AccountStatusCodes"/>.</summary>
public enum AccountStatus
{
    PendingEmailVerification = 1,
    Active = 2,
    Suspended = 3,
    Deleted = 4,
}

public static class AccountStatusCodes
{
    public const string PendingEmailVerification = "PENDING_EMAIL_VERIFICATION";
    public const string Active = "ACTIVE";
    public const string Suspended = "SUSPENDED";
    public const string Deleted = "DELETED";

    public static string ToCode(AccountStatus status) => status switch
    {
        AccountStatus.PendingEmailVerification => PendingEmailVerification,
        AccountStatus.Active => Active,
        AccountStatus.Suspended => Suspended,
        AccountStatus.Deleted => Deleted,
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static AccountStatus FromCode(string code) => code switch
    {
        PendingEmailVerification => AccountStatus.PendingEmailVerification,
        Active => AccountStatus.Active,
        Suspended => AccountStatus.Suspended,
        Deleted => AccountStatus.Deleted,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown account status."),
    };
}
