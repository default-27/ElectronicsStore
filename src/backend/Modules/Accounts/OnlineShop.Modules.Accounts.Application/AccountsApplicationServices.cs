using OnlineShop.Modules.Accounts.Application.Addresses;
using OnlineShop.Modules.Accounts.Application.Administration;
using OnlineShop.Modules.Accounts.Application.Authentication;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Application.Passwords;
using OnlineShop.Modules.Accounts.Application.Profile;
using OnlineShop.Modules.Accounts.Application.Registration;
using OnlineShop.Modules.Accounts.Application.Sessions;

namespace OnlineShop.Modules.Accounts.Application;

/// <summary>Use-case types registered (scoped) by the composition root.</summary>
public static class AccountsApplicationServices
{
    public static IReadOnlyList<Type> UseCaseTypes { get; } =
    [
        typeof(ChallengeIssuer),
        typeof(RegistrationService),
        typeof(AccountAuthenticationService),
        typeof(SessionService),
        typeof(PasswordService),
        typeof(EmailChangeService),
        typeof(ProfileService),
        typeof(AddressService),
        typeof(UserAdministrationService),
    ];
}
