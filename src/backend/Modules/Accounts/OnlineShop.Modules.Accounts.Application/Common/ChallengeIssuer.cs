using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Domain.Challenges;

namespace OnlineShop.Modules.Accounts.Application.Common;

/// <summary>Replaces the user's pending challenge of a purpose with a new one and returns the raw code/token (never stored).</summary>
public sealed class ChallengeIssuer(
    IVerificationChallengeRepository challenges,
    ISecretGenerator generator,
    ISecretHasher hasher,
    AccountsOptions options)
{
    public const int CodeDigits = 6;

    public async Task<IssuedChallenge> IssueAsync(
        Guid userId,
        ChallengePurpose purpose,
        string destinationNormalized,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await challenges.RevokePendingAsync(userId, purpose, now, cancellationToken).ConfigureAwait(false);

        var token = purpose == ChallengePurpose.PasswordReset ? generator.NewUrlToken() : generator.NewNumericCode(CodeDigits);
        var lifetime = purpose switch
        {
            ChallengePurpose.EmailVerify => options.EmailVerificationCodeLifetime,
            ChallengePurpose.EmailChange => options.EmailChangeCodeLifetime,
            _ => options.PasswordResetTokenLifetime,
        };

        var challenge = VerificationChallenge.Issue(
            Guid.CreateVersion7(now),
            userId,
            purpose,
            destinationNormalized,
            hasher.HashChallengeToken(userId, purpose, token),
            options.ChallengeMaxAttempts,
            lifetime,
            now);
        challenges.Add(challenge);

        return new IssuedChallenge(challenge, token);
    }

    public bool Matches(VerificationChallenge challenge, string? token) =>
        !string.IsNullOrWhiteSpace(token)
        && hasher.ChallengeTokenMatches(challenge.TokenHash, challenge.UserId, challenge.Purpose, token.Trim());

    public static UseCaseError ToError(ChallengeCheckResult result, UseCaseError invalid) => result switch
    {
        ChallengeCheckResult.Expired => invalid == AccountsErrors.ResetTokenInvalid ? invalid : AccountsErrors.CodeExpired,
        ChallengeCheckResult.Locked => invalid == AccountsErrors.ResetTokenInvalid ? invalid : AccountsErrors.CodeLocked,
        _ => invalid,
    };
}

public sealed record IssuedChallenge(VerificationChallenge Challenge, string Token);
