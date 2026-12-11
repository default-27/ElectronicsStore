using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Contracts;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;
using OnlineShop.Modules.Cart.Contracts;
using OnlineShop.Modules.Checkout.Contracts;

namespace OnlineShop.Modules.Accounts.Application.Profile;

public sealed record ProfileView(
    Guid UserId,
    string Email,
    string FirstName,
    string LastName,
    string? Phone,
    IReadOnlyList<string> Roles,
    DateTimeOffset? EmailVerifiedAt,
    DateTimeOffset CreatedAt);

/// <summary>Profile, phone and account deletion for the authenticated user (FR-CUST-*, FR-PHONE-*, FR-ACCOUNT-DEL-*).</summary>
public sealed class ProfileService(
    IUserRepository users,
    IUserSessionRepository sessions,
    IVerificationChallengeRepository challenges,
    IUserAddressRepository addresses,
    IAccountsUnitOfWork unitOfWork,
    IAccountsMessagePublisher publisher,
    IPasswordHasher passwordHasher,
    AccountsOptions options,
    TimeProvider clock)
{
    public async Task<Result<ProfileView>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        return user is null ? AccountsErrors.UserNotFound : ToView(user);
    }

    public Task<Result<ProfileView>> UpdateNameAsync(Guid userId, string? firstName, string? lastName, CancellationToken cancellationToken) =>
        Mutate(userId, (user, now) =>
        {
            user.UpdateName(PersonName.Create(firstName, lastName), now);
            return Task.FromResult<UseCaseError?>(null);
        }, cancellationToken);

    /// <summary>Adds or replaces the phone (normalized, globally unique, change cooldown).</summary>
    public Task<Result<ProfileView>> SetPhoneAsync(Guid userId, string? phone, CancellationToken cancellationToken) =>
        Mutate(userId, async (user, now) =>
        {
            var number = PhoneNumber.Create(phone);
            if (await users.PhoneInUseAsync(number.E164, user.Id, cancellationToken).ConfigureAwait(false))
            {
                return AccountsErrors.PhoneTaken;
            }

            user.SetPhone(number, options.PhoneChangeCooldown, now);
            return null;
        }, cancellationToken);

    public Task<Result<ProfileView>> RemovePhoneAsync(Guid userId, CancellationToken cancellationToken) =>
        Mutate(userId, (user, now) =>
        {
            user.RemovePhone(now);
            return Task.FromResult<UseCaseError?>(null);
        }, cancellationToken);

    /// <summary>
    /// Deletes the account after re-authentication: revokes sessions and challenges, removes addresses
    /// and roles, anonymizes the retained row (same Id), clears the cart and cancels pre-confirm checkout.
    /// Orders, payments and invoices keep referencing the UserId; payment-protected stock is not released here.
    /// </summary>
    public Task<Result> DeleteAccountAsync(Guid userId, string? currentPassword, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var candidate = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
            if (candidate is null)
            {
                return AccountsErrors.UserNotFound;
            }

            if (string.IsNullOrEmpty(currentPassword) || !passwordHasher.Verify(currentPassword, candidate.PasswordHash))
            {
                return AccountsErrors.CurrentPasswordInvalid;
            }

            var unusableHash = passwordHasher.CreateUnusableHash();
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                return AccountsErrors.UserNotFound;
            }

            await sessions.RevokeAllAsync(user.Id, SessionRevokeReasons.AccountDeleted, now, cancellationToken).ConfigureAwait(false);
            await challenges.RevokePendingAsync(user.Id, null, now, cancellationToken).ConfigureAwait(false);
            await addresses.DeleteAllAsync(user.Id, cancellationToken).ConfigureAwait(false);
            user.Anonymize(unusableHash, now);

            await publisher.PublishAsync(new ClearCart(user.Id, ClearCartReasons.AccountDeleted, now), cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(
                new CancelPreConfirmCheckout(user.Id, null, CheckoutCancellationScope.AllDevices, ClearCartReasons.AccountDeleted, now),
                cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(new UserAccountDeleted(user.Id, now), cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    private Task<Result<ProfileView>> Mutate(Guid userId, Func<User, DateTimeOffset, Task<UseCaseError?>> change, CancellationToken cancellationToken) =>
        UseCase.Run<ProfileView>(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                return AccountsErrors.UserNotFound;
            }

            if (await change(user, now).ConfigureAwait(false) is { } error)
            {
                return error;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ToView(user);
        });

    private static ProfileView ToView(User user) =>
        new(user.Id, user.Email, user.FirstName, user.LastName, user.PhoneE164, user.RoleCodes, user.EmailVerifiedAt, user.CreatedAt);
}
