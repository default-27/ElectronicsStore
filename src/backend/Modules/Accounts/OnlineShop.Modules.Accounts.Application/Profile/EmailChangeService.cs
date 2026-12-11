using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;
using OnlineShop.Modules.Notifications.Contracts;

namespace OnlineShop.Modules.Accounts.Application.Profile;

/// <summary>
/// Email change (FR-PASS-007/008/009/012). Starting a change keeps the current email, sets the
/// account to PENDING_EMAIL_VERIFICATION and revokes all sessions; confirming the code sent to the
/// new address atomically replaces the email and reactivates the account.
/// </summary>
public sealed class EmailChangeService(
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
    public Task<Result> RequestAsync(Guid userId, string? newEmail, string? currentPassword, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var email = EmailAddress.Create(newEmail, "newEmail");
            var candidate = await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false);
            if (candidate is null)
            {
                return AccountsErrors.UserNotFound;
            }

            if (string.IsNullOrEmpty(currentPassword) || !passwordHasher.Verify(currentPassword, candidate.PasswordHash))
            {
                return AccountsErrors.CurrentPasswordInvalid;
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                return AccountsErrors.UserNotFound;
            }

            user.StartEmailChange(email, options.EmailChangeCooldown, now);
            if (await users.EmailInUseAsync(email.Normalized, cancellationToken).ConfigureAwait(false))
            {
                return AccountsErrors.EmailTaken with { Field = "newEmail" };
            }

            var issued = await challengeIssuer
                .IssueAsync(user.Id, ChallengePurpose.EmailChange, email.Normalized, now, cancellationToken)
                .ConfigureAwait(false);
            await sessions.RevokeAllAsync(user.Id, SessionRevokeReasons.EmailChange, now, cancellationToken).ConfigureAwait(false);
            await publisher.PublishAsync(
                new SendEmailChangeVerificationEmail(Guid.CreateVersion7(now), user.Id, email.Value, user.FirstName, issued.Token, issued.Challenge.ExpiresAt),
                cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    /// <summary>Confirms with the account's current email and the code sent to the new address.</summary>
    public Task<Result> ConfirmAsync(string? currentEmail, string? code, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (string.IsNullOrWhiteSpace(currentEmail) || string.IsNullOrWhiteSpace(code))
            {
                return AccountsErrors.CodeInvalid;
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var user = await users.GetByEmailForUpdateAsync(EmailAddress.Normalize(currentEmail), cancellationToken).ConfigureAwait(false);
            if (user is null || !user.HasEmailChangePending)
            {
                return AccountsErrors.CodeInvalid;
            }

            var challenge = await challenges
                .GetPendingForUpdateAsync(user.Id, ChallengePurpose.EmailChange, cancellationToken)
                .ConfigureAwait(false);
            if (challenge is null)
            {
                return AccountsErrors.CodeInvalid;
            }

            var result = challenge.Check(challengeIssuer.Matches(challenge, code), now);
            if (result == ChallengeCheckResult.Accepted)
            {
                // The unique index on email_normalized is authoritative if another account took the address meanwhile.
                user.CompleteEmailChange(EmailAddress.Create(challenge.DestinationNormalized), now);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return result == ChallengeCheckResult.Accepted
                ? Result.Success()
                : ChallengeIssuer.ToError(result, AccountsErrors.CodeInvalid);
        });
}
