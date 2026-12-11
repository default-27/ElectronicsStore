using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;
using OnlineShop.Modules.Notifications.Contracts;

namespace OnlineShop.Modules.Accounts.Application.Passwords;

/// <summary>Forgot/reset password and authenticated password change (FR-PASS-001..006, 010, 011).</summary>
public sealed class PasswordService(
    IUserRepository users,
    IUserSessionRepository sessions,
    IVerificationChallengeRepository challenges,
    IAccountsUnitOfWork unitOfWork,
    IAccountsMessagePublisher publisher,
    IPasswordHasher passwordHasher,
    ChallengeIssuer challengeIssuer,
    AccountsOptions options,
    TimeProvider clock)
{
    /// <summary>Always succeeds; a reset email is sent only to an existing active account.</summary>
    public Task<Result> ForgotAsync(string? email, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return Result.Success();
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByEmailForUpdateAsync(EmailAddress.Normalize(email), cancellationToken).ConfigureAwait(false);
            if (user is null || !user.IsActive)
            {
                return Result.Success();
            }

            var issued = await challengeIssuer
                .IssueAsync(user.Id, ChallengePurpose.PasswordReset, user.EmailNormalized, now, cancellationToken)
                .ConfigureAwait(false);
            await publisher.PublishAsync(
                new SendPasswordResetEmail(Guid.CreateVersion7(now), user.Id, user.Email, user.FirstName, issued.Token, issued.Challenge.ExpiresAt),
                cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    /// <summary>Consumes the single-use reset token, sets the new password and revokes every device session.</summary>
    public Task<Result> ResetAsync(string? email, string? token, string? newPassword, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (PasswordPolicy.Validate(newPassword, options.MinPasswordLength, "newPassword") is { } passwordError)
            {
                return passwordError;
            }

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                return AccountsErrors.ResetTokenInvalid;
            }

            var newHash = passwordHasher.Hash(newPassword!);
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var user = await users.GetByEmailForUpdateAsync(EmailAddress.Normalize(email), cancellationToken).ConfigureAwait(false);
            if (user is null || !user.IsActive)
            {
                return AccountsErrors.ResetTokenInvalid;
            }

            var challenge = await challenges
                .GetPendingForUpdateAsync(user.Id, ChallengePurpose.PasswordReset, cancellationToken)
                .ConfigureAwait(false);
            if (challenge is null)
            {
                return AccountsErrors.ResetTokenInvalid;
            }

            var result = challenge.Check(challengeIssuer.Matches(challenge, token), now);
            if (result == ChallengeCheckResult.Accepted)
            {
                user.ChangePasswordHash(newHash, now);
                user.ClearFailedLogins(now);
                await sessions.RevokeAllAsync(user.Id, SessionRevokeReasons.PasswordReset, now, cancellationToken).ConfigureAwait(false);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return result == ChallengeCheckResult.Accepted
                ? Result.Success()
                : ChallengeIssuer.ToError(result, AccountsErrors.ResetTokenInvalid);
        });

    /// <summary>
    /// Changes the password after re-authenticating with the current one (FR-PASS-002). No cooldown
    /// applies (FR-PASS-010). All device sessions are revoked (FR-PASS-011).
    /// </summary>
    public Task<Result> ChangeAsync(Guid userId, string? currentPassword, string? newPassword, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (PasswordPolicy.Validate(newPassword, options.MinPasswordLength, "newPassword") is { } passwordError)
            {
                return passwordError;
            }

            var candidate = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
            if (candidate is null)
            {
                return AccountsErrors.UserNotFound;
            }

            var checkedHash = candidate.PasswordHash;
            if (string.IsNullOrEmpty(currentPassword) || !passwordHasher.Verify(currentPassword, checkedHash))
            {
                return AccountsErrors.CurrentPasswordInvalid;
            }

            var newHash = passwordHasher.Hash(newPassword!);
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false);
            if (user is null || user.PasswordHash != checkedHash)
            {
                return AccountsErrors.ConcurrentChange;
            }

            user.ChangePasswordHash(newHash, now);
            await sessions.RevokeAllAsync(user.Id, SessionRevokeReasons.PasswordChanged, now, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });
}
