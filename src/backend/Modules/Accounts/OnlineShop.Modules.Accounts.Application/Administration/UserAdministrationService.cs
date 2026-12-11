using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Application.Administration;

/// <summary>
/// ADMIN use cases owned by Accounts: role membership and deactivation (FR-AUTH-008). Any change
/// revokes the target's sessions so stale role claims or access cannot be used.
/// </summary>
public sealed class UserAdministrationService(
    IUserRepository users,
    IUserSessionRepository sessions,
    IAccountsUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public Task<Result> GrantRoleAsync(Guid targetUserId, string? roleCode, CancellationToken cancellationToken) =>
        ChangeRoleAsync(targetUserId, roleCode, grant: true, cancellationToken);

    public Task<Result> RevokeRoleAsync(Guid targetUserId, string? roleCode, CancellationToken cancellationToken) =>
        ChangeRoleAsync(targetUserId, roleCode, grant: false, cancellationToken);

    public Task<Result> SuspendAsync(Guid targetUserId, CancellationToken cancellationToken) =>
        Change(targetUserId, (user, now) =>
        {
            user.Suspend(now);
            return SessionRevokeReasons.AccountSuspended;
        }, cancellationToken);

    public Task<Result> ReactivateAsync(Guid targetUserId, CancellationToken cancellationToken) =>
        Change(targetUserId, (user, now) =>
        {
            user.Reactivate(now);
            return null;
        }, cancellationToken);

    private Task<Result> ChangeRoleAsync(Guid targetUserId, string? roleCode, bool grant, CancellationToken cancellationToken)
    {
        var role = Role.FindByCode(roleCode);
        if (role is null)
        {
            return Task.FromResult<Result>(AccountsErrors.RoleUnknown);
        }

        return Change(targetUserId, (user, now) =>
        {
            var changed = grant ? user.GrantRole(role.Id, now) : user.RevokeRole(role.Id, now);
            return changed ? SessionRevokeReasons.RoleChanged : null;
        }, cancellationToken);
    }

    /// <param name="change">Applies the change and returns a revoke reason when sessions must be revoked.</param>
    private Task<Result> Change(Guid targetUserId, Func<User, DateTimeOffset, string?> change, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(targetUserId, cancellationToken).ConfigureAwait(false);
            if (user is null || user.Status == AccountStatus.Deleted)
            {
                return AccountsErrors.UserNotFound;
            }

            if (change(user, now) is { } revokeReason)
            {
                await sessions.RevokeAllAsync(user.Id, revokeReason, now, cancellationToken).ConfigureAwait(false);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });
}
