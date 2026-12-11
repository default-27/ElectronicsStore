using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Users;
using OnlineShop.Modules.Notifications.Contracts;

namespace OnlineShop.Modules.Accounts.Application.Registration;

public sealed record RegisterCommand(string? Email, string? Password, string? FirstName, string? LastName, string? Phone);

public sealed record RegisteredUser(Guid UserId, string Email);

/// <summary>Registration, email verification and verification resend (FR-AUTH-001..007, FR-EMAIL-001..008).</summary>
public sealed class RegistrationService(
    IUserRepository users,
    IVerificationChallengeRepository challenges,
    IAccountsUnitOfWork unitOfWork,
    IAccountsMessagePublisher publisher,
    IPasswordHasher passwordHasher,
    ChallengeIssuer challengeIssuer,
    AccountsOptions options,
    TimeProvider clock)
{
    public Task<Result<RegisteredUser>> RegisterAsync(RegisterCommand command, CancellationToken cancellationToken) =>
        UseCase.Run<RegisteredUser>(async () =>
        {
            ArgumentNullException.ThrowIfNull(command);

            var email = EmailAddress.Create(command.Email);
            var name = PersonName.Create(command.FirstName, command.LastName);
            var phone = string.IsNullOrWhiteSpace(command.Phone) ? null : PhoneNumber.Create(command.Phone);
            if (PasswordPolicy.Validate(command.Password, options.MinPasswordLength) is { } passwordError)
            {
                return passwordError;
            }

            if (await users.EmailInUseAsync(email.Normalized, cancellationToken).ConfigureAwait(false))
            {
                return AccountsErrors.EmailTaken;
            }

            if (phone is not null && await users.PhoneInUseAsync(phone.E164, null, cancellationToken).ConfigureAwait(false))
            {
                return AccountsErrors.PhoneTaken;
            }

            var passwordHash = passwordHasher.Hash(command.Password!);
            var now = clock.GetUtcNow();
            var user = User.Register(Guid.CreateVersion7(now), email, passwordHash, name, phone, now);

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            users.Add(user);
            var issued = await challengeIssuer
                .IssueAsync(user.Id, ChallengePurpose.EmailVerify, user.EmailNormalized, now, cancellationToken)
                .ConfigureAwait(false);
            await PublishVerificationAsync(user, issued, cancellationToken).ConfigureAwait(false);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new RegisteredUser(user.Id, user.Email);
        });

    /// <summary>Consumes the email verification code and activates the account. Unknown emails get the same error as wrong codes.</summary>
    public Task<Result> VerifyEmailAsync(string? email, string? code, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                return AccountsErrors.CodeInvalid;
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var user = await users.GetByEmailForUpdateAsync(EmailAddress.Normalize(email), cancellationToken).ConfigureAwait(false);
            if (user is null || !user.IsAwaitingFirstVerification)
            {
                return AccountsErrors.CodeInvalid;
            }

            var challenge = await challenges
                .GetPendingForUpdateAsync(user.Id, ChallengePurpose.EmailVerify, cancellationToken)
                .ConfigureAwait(false);
            if (challenge is null)
            {
                return AccountsErrors.CodeInvalid;
            }

            var result = challenge.Check(challengeIssuer.Matches(challenge, code), now);
            if (result == ChallengeCheckResult.Accepted)
            {
                user.MarkEmailVerified(now);
            }

            // Failed attempts are persisted too: the attempt limit must survive the request.
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return result == ChallengeCheckResult.Accepted
                ? Result.Success()
                : ChallengeIssuer.ToError(result, AccountsErrors.CodeInvalid);
        });

    /// <summary>
    /// Re-sends the pending verification (new account or email change). Always succeeds so the
    /// response never reveals whether the email belongs to an account.
    /// </summary>
    public Task<Result> ResendVerificationAsync(string? email, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return Result.Success();
            }

            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var user = await users.GetByEmailForUpdateAsync(EmailAddress.Normalize(email), cancellationToken).ConfigureAwait(false);
            if (user is null)
            {
                return Result.Success();
            }

            if (user.IsAwaitingFirstVerification)
            {
                var issued = await challengeIssuer
                    .IssueAsync(user.Id, ChallengePurpose.EmailVerify, user.EmailNormalized, now, cancellationToken)
                    .ConfigureAwait(false);
                await PublishVerificationAsync(user, issued, cancellationToken).ConfigureAwait(false);
            }
            else if (user.HasEmailChangePending)
            {
                var latest = await challenges.GetLatestAsync(user.Id, ChallengePurpose.EmailChange, cancellationToken).ConfigureAwait(false);
                if (latest is null)
                {
                    return Result.Success();
                }

                var issued = await challengeIssuer
                    .IssueAsync(user.Id, ChallengePurpose.EmailChange, latest.DestinationNormalized, now, cancellationToken)
                    .ConfigureAwait(false);
                await publisher.PublishAsync(
                    new SendEmailChangeVerificationEmail(
                        Guid.CreateVersion7(now),
                        user.Id,
                        latest.DestinationNormalized,
                        user.FirstName,
                        issued.Token,
                        issued.Challenge.ExpiresAt),
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                return Result.Success();
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    private Task PublishVerificationAsync(User user, IssuedChallenge issued, CancellationToken cancellationToken) =>
        publisher.PublishAsync(
            new SendEmailVerificationEmail(
                Guid.CreateVersion7(clock.GetUtcNow()),
                user.Id,
                user.Email,
                user.FirstName,
                issued.Token,
                issued.Challenge.ExpiresAt),
            cancellationToken);
}
