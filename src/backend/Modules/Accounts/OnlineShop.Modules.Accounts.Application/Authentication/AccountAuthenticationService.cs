using System.Net;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;
using OnlineShop.Modules.Cart.Contracts;
using OnlineShop.Modules.Checkout.Contracts;

namespace OnlineShop.Modules.Accounts.Application.Authentication;

public sealed record LoginCommand(string? Email, string? Password, string? DeviceName, string? UserAgent, IPAddress? IpAddress);

/// <summary>The identity placed in the short-lived credential. Roles always come from the database.</summary>
public sealed record SessionPrincipal(Guid UserId, Guid SessionId, IReadOnlyList<string> Roles);

/// <summary>A new device session. <see cref="SessionSecret"/> is returned once and only its hash is stored.</summary>
public sealed record AuthenticatedSession(SessionPrincipal Principal, string SessionSecret, DateTimeOffset SessionExpiresAt);

/// <summary>Login, refresh, logout, logout-all and per-request session validation (FR-AUTH-020..032).</summary>
public sealed class AccountAuthenticationService(
    IUserRepository users,
    IUserSessionRepository sessions,
    IAccountsUnitOfWork unitOfWork,
    IAccountsMessagePublisher publisher,
    IPasswordHasher passwordHasher,
    ISecretHasher secretHasher,
    ISecretGenerator secretGenerator,
    AccountsOptions options,
    TimeProvider clock)
{
    private readonly Lazy<string> timingDummyHash = new(() => passwordHasher.Hash("timing-equalization-only"));

    public Task<Result<AuthenticatedSession>> LoginAsync(LoginCommand command, CancellationToken cancellationToken) =>
        UseCase.Run<AuthenticatedSession>(async () =>
        {
            ArgumentNullException.ThrowIfNull(command);
            if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrEmpty(command.Password))
            {
                return AccountsErrors.InvalidCredentials;
            }

            var candidate = await users.GetByEmailAsync(EmailAddress.Normalize(command.Email), cancellationToken).ConfigureAwait(false);
            if (candidate is null)
            {
                // Same cost as a real check, so response time does not reveal unknown emails.
                passwordHasher.Verify(command.Password, timingDummyHash.Value);
                return AccountsErrors.InvalidCredentials;
            }

            var now = clock.GetUtcNow();
            if (candidate.IsLoginBlocked(now))
            {
                return AccountsErrors.InvalidCredentials;
            }

            // Hash verification is slow: do it before taking the row lock.
            var checkedHash = candidate.PasswordHash;
            var passwordMatches = passwordHasher.Verify(command.Password, checkedHash);

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(candidate.Id, cancellationToken).ConfigureAwait(false);
            if (user is null || user.IsLoginBlocked(now))
            {
                return AccountsErrors.InvalidCredentials;
            }

            if (!passwordMatches || user.PasswordHash != checkedHash)
            {
                user.RecordFailedLogin(options.FailedLoginPolicy, now);
                await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return AccountsErrors.InvalidCredentials;
            }

            if (!user.IsActive)
            {
                return user.Status == AccountStatus.PendingEmailVerification
                    ? AccountsErrors.EmailNotVerified
                    : AccountsErrors.AccountInactive;
            }

            user.ClearFailedLogins(now);
            var secret = secretGenerator.NewSessionSecret();
            var session = UserSession.Start(
                Guid.CreateVersion7(now),
                user.Id,
                secretHasher.HashSessionSecret(secret),
                command.DeviceName,
                command.UserAgent,
                command.IpAddress,
                options.DeviceSessionLifetime,
                now);
            sessions.Add(session);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new AuthenticatedSession(new SessionPrincipal(user.Id, session.Id, user.RoleCodes), secret, session.ExpiresAt);
        });

    /// <summary>
    /// Issues a new short-lived credential for an existing device session (FR-AUTH-026/027/028).
    /// Locks the session row so a concurrent revocation cannot be overtaken.
    /// </summary>
    public Task<Result<SessionPrincipal>> RefreshAsync(
        Guid sessionId,
        string? sessionSecret,
        bool hasValidAccessCredential,
        CancellationToken cancellationToken) =>
        UseCase.Run<SessionPrincipal>(async () =>
        {
            if (hasValidAccessCredential)
            {
                return AccountsErrors.SessionStillValid;
            }

            if (string.IsNullOrEmpty(sessionSecret))
            {
                return AccountsErrors.SessionInvalid;
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var session = await sessions.GetByIdForUpdateAsync(sessionId, cancellationToken).ConfigureAwait(false);
            if (session is null || !secretHasher.SessionSecretMatches(session.SecretHash, sessionSecret) || !session.IsActive(now))
            {
                return AccountsErrors.SessionInvalid;
            }

            var user = await users.GetByIdAsync(session.UserId, cancellationToken).ConfigureAwait(false);
            if (user is null || !user.IsActive)
            {
                return AccountsErrors.SessionInvalid;
            }

            session.MarkUsed(now);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new SessionPrincipal(user.Id, session.Id, user.RoleCodes);
        });

    /// <summary>
    /// Logout (FR-AUTH-030): revokes this device's session and clears the shared cart. Checkout
    /// cancels its pre-confirm checkout only if this device owns it.
    /// </summary>
    public Task<Result> LogoutAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var session = await sessions.GetByIdForUpdateAsync(sessionId, cancellationToken).ConfigureAwait(false);
            if (session is not null && session.UserId == userId)
            {
                session.Revoke(SessionRevokeReasons.Logout, now);
            }

            await publisher.PublishAsync(new ClearCart(userId, ClearCartReasons.Logout, now), cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(
                new CancelPreConfirmCheckout(userId, sessionId, CheckoutCancellationScope.Device, ClearCartReasons.Logout, now),
                cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    /// <summary>Logout from all devices (FR-AUTH-031).</summary>
    public Task<Result> LogoutAllAsync(Guid userId, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            await sessions.RevokeAllAsync(userId, SessionRevokeReasons.LogoutAll, now, cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(new ClearCart(userId, ClearCartReasons.LogoutAll, now), cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(
                new CancelPreConfirmCheckout(userId, null, CheckoutCancellationScope.AllDevices, ClearCartReasons.LogoutAll, now),
                cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    /// <summary>
    /// Validates the credential on every authenticated request: the session exists, belongs to the
    /// user, is unrevoked and unexpired, the user is active, and the credential's roles still match.
    /// </summary>
    public async Task<bool> ValidateSessionAsync(
        Guid userId,
        Guid sessionId,
        IReadOnlyCollection<string> credentialRoles,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credentialRoles);

        var now = clock.GetUtcNow();
        var session = await sessions.GetByIdAsync(sessionId, cancellationToken).ConfigureAwait(false);
        if (session is null || session.UserId != userId || !session.IsActive(now))
        {
            return false;
        }

        var user = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
        return user is not null
            && user.IsActive
            && user.RoleCodes.SequenceEqual(credentialRoles.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }
}
