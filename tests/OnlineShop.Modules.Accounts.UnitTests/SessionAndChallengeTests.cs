using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;

namespace OnlineShop.Modules.Accounts.UnitTests;

public sealed class SessionAndChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static VerificationChallenge NewChallenge(int maxAttempts = 5) => VerificationChallenge.Issue(
        Guid.CreateVersion7(), Guid.CreateVersion7(), ChallengePurpose.EmailVerify, "jane@example.com", "hash", maxAttempts, TimeSpan.FromMinutes(30), Now);

    [Fact] // FR-EMAIL-003, FR-EMAIL-006, FR-PASS-006: single use
    public void A_matching_code_is_accepted_once()
    {
        var challenge = NewChallenge();

        Assert.Equal(ChallengeCheckResult.Accepted, challenge.Check(true, Now));
        Assert.Equal(ChallengeStatus.Consumed, challenge.Status);
        Assert.Equal(ChallengeCheckResult.NotPending, challenge.Check(true, Now));
    }

    [Fact] // FR-EMAIL-005, FR-PASS-005
    public void An_expired_challenge_is_rejected_even_with_the_right_code()
    {
        var challenge = NewChallenge();

        Assert.Equal(ChallengeCheckResult.Expired, challenge.Check(true, Now.AddMinutes(30)));
        Assert.Equal(ChallengeStatus.Expired, challenge.Status);
    }

    [Fact] // FR-EMAIL-004, FR-EMAIL-008
    public void Wrong_codes_count_attempts_and_lock_at_the_limit()
    {
        var challenge = NewChallenge(maxAttempts: 3);

        Assert.Equal(ChallengeCheckResult.Invalid, challenge.Check(false, Now));
        Assert.Equal(ChallengeCheckResult.Invalid, challenge.Check(false, Now));
        Assert.Equal(ChallengeCheckResult.Locked, challenge.Check(false, Now));
        Assert.Equal(ChallengeCheckResult.Locked, challenge.Check(true, Now));
        Assert.Equal(3, challenge.AttemptCount);
    }

    [Fact]
    public void Revoked_challenges_cannot_be_used()
    {
        var challenge = NewChallenge();
        challenge.Revoke(Now);

        Assert.Equal(ChallengeCheckResult.NotPending, challenge.Check(true, Now));
    }

    [Fact] // FR-AUTH-024, FR-AUTH-029, FR-AUTH-032
    public void Sessions_have_a_fixed_expiry_and_keep_their_first_revoke_reason()
    {
        var session = UserSession.Start(Guid.CreateVersion7(), Guid.CreateVersion7(), "hash", "Laptop", new string('u', 600), null, TimeSpan.FromDays(30), Now);

        Assert.Equal(500, session.UserAgent!.Length);
        Assert.True(session.IsActive(Now.AddDays(29)));
        session.MarkUsed(Now.AddDays(10));
        Assert.Equal(Now.AddDays(30), session.ExpiresAt);
        Assert.False(session.IsActive(Now.AddDays(30)));

        session.Revoke(SessionRevokeReasons.Logout, Now);
        session.Revoke(SessionRevokeReasons.LogoutAll, Now.AddMinutes(1));
        Assert.False(session.IsActive(Now));
        Assert.Equal(SessionRevokeReasons.Logout, session.RevokeReason);
    }
}
