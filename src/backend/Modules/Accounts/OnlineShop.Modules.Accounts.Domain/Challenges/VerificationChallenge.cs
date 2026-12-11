namespace OnlineShop.Modules.Accounts.Domain.Challenges;

public enum ChallengePurpose { EmailVerify = 1, EmailChange = 2, PasswordReset = 3, }

public enum ChallengeStatus { Pending = 1, Consumed = 2, Expired = 3, Revoked = 4, Locked = 5, }

public enum ChallengeCheckResult { Accepted = 1, Invalid = 2, Expired = 3, Locked = 4, NotPending = 5, }

/// <summary>
/// Expiring, single-use, attempt-limited challenge for email verification, email change and
/// password reset. Stores only a hash/HMAC of the code or token.
/// </summary>
public sealed class VerificationChallenge
{
    private VerificationChallenge() {  }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public ChallengePurpose Purpose { get; private set; }
    public string DestinationNormalized { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;
    public ChallengeStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static VerificationChallenge Issue(
        Guid id,
        Guid userId,
        ChallengePurpose purpose,
        string destinationNormalized,
        string tokenHash,
        int maxAttempts,
        TimeSpan lifetime,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationNormalized);
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);

        return new VerificationChallenge
        {
            Id = id,
            UserId = userId,
            Purpose = purpose,
            DestinationNormalized = destinationNormalized,
            TokenHash = tokenHash,
            Status = ChallengeStatus.Pending,
            MaxAttempts = maxAttempts,
            ExpiresAt = now + lifetime,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// Applies one guess. A match consumes the challenge (single use); a miss counts an attempt
    /// and locks the challenge when the limit is reached; an expired challenge is marked expired.
    /// </summary>
    public ChallengeCheckResult Check(bool tokenMatches, DateTimeOffset now)
    {
        if (Status != ChallengeStatus.Pending)
        {
            return Status switch
            {
                ChallengeStatus.Locked => ChallengeCheckResult.Locked,
                ChallengeStatus.Expired => ChallengeCheckResult.Expired,
                _ => ChallengeCheckResult.NotPending,
            };
        }

        if (ExpiresAt <= now)
        {
            Status = ChallengeStatus.Expired;
            return ChallengeCheckResult.Expired;
        }

        if (!tokenMatches)
        {
            AttemptCount++;
            if (AttemptCount >= MaxAttempts)
            {
                Status = ChallengeStatus.Locked;
                return ChallengeCheckResult.Locked;
            }

            return ChallengeCheckResult.Invalid;
        }

        Status = ChallengeStatus.Consumed;
        ConsumedAt = now;
        return ChallengeCheckResult.Accepted;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (Status != ChallengeStatus.Pending)
        {
            return;
        }

        Status = ChallengeStatus.Revoked;
        RevokedAt = now;
    }
}

public static class ChallengeCodes
{
    public static string PurposeCode(ChallengePurpose purpose) => purpose switch
    {
        ChallengePurpose.EmailVerify => "EMAIL_VERIFY",
        ChallengePurpose.EmailChange => "EMAIL_CHANGE",
        ChallengePurpose.PasswordReset => "PASSWORD_RESET",
        _ => throw new ArgumentOutOfRangeException(nameof(purpose)),
    };

    public static ChallengePurpose PurposeFromCode(string code) => code switch
    {
        "EMAIL_VERIFY" => ChallengePurpose.EmailVerify,
        "EMAIL_CHANGE" => ChallengePurpose.EmailChange,
        "PASSWORD_RESET" => ChallengePurpose.PasswordReset,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown challenge purpose."),
    };

    public static string StatusCode(ChallengeStatus status) => status switch
    {
        ChallengeStatus.Pending => "PENDING",
        ChallengeStatus.Consumed => "CONSUMED",
        ChallengeStatus.Expired => "EXPIRED",
        ChallengeStatus.Revoked => "REVOKED",
        ChallengeStatus.Locked => "LOCKED",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    public static ChallengeStatus StatusFromCode(string code) => code switch
    {
        "PENDING" => ChallengeStatus.Pending,
        "CONSUMED" => ChallengeStatus.Consumed,
        "EXPIRED" => ChallengeStatus.Expired,
        "REVOKED" => ChallengeStatus.Revoked,
        "LOCKED" => ChallengeStatus.Locked,
        _ => throw new ArgumentOutOfRangeException(nameof(code), code, "Unknown challenge status."),
    };
}
