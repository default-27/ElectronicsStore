using Microsoft.EntityFrameworkCore;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Addresses;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Infrastructure.Persistence.Repositories;

// Plain reads are AsNoTracking so a later "ForUpdate" read in the same scope always returns
// the locked, current row instead of an identity-resolved stale instance.

internal sealed class UserRepository(AccountsDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<User?> GetByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.FromSql($"SELECT * FROM accounts.users WHERE id = {userId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    public Task<User?> GetByEmailAsync(string emailNormalized, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.EmailNormalized == emailNormalized, cancellationToken);

    public Task<User?> GetByEmailForUpdateAsync(string emailNormalized, CancellationToken cancellationToken) =>
        db.Users.FromSql($"SELECT * FROM accounts.users WHERE email_normalized = {emailNormalized} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> EmailInUseAsync(string emailNormalized, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.EmailNormalized == emailNormalized, cancellationToken);

    public Task<bool> PhoneInUseAsync(string phoneE164, Guid? exceptUserId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.PhoneE164 == phoneE164 && (exceptUserId == null || u.Id != exceptUserId), cancellationToken);

    public void Add(User user) => db.Users.Add(user);
}

internal sealed class UserSessionRepository(AccountsDbContext db) : IUserSessionRepository
{
    public Task<UserSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.UserSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public Task<UserSession?> GetByIdForUpdateAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.UserSessions.FromSql($"SELECT * FROM accounts.user_sessions WHERE id = {sessionId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var query = db.UserSessions.AsNoTracking().Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new PagedResult<UserSession>(items, page.Page, page.PageSize, total);
    }

    public Task<int> RevokeAllAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(s => s.RevokedAt, now)
                    .SetProperty(s => s.RevokeReason, reason),
                cancellationToken);

    public void Add(UserSession session) => db.UserSessions.Add(session);
}

internal sealed class VerificationChallengeRepository(AccountsDbContext db) : IVerificationChallengeRepository
{
    public Task<VerificationChallenge?> GetPendingForUpdateAsync(Guid userId, ChallengePurpose purpose, CancellationToken cancellationToken)
    {
        var purposeCode = ChallengeCodes.PurposeCode(purpose);
        return db.VerificationChallenges
            .FromSql($"SELECT * FROM accounts.verification_challenges WHERE user_id = {userId} AND purpose = {purposeCode} AND status = 'PENDING' FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<VerificationChallenge?> GetLatestAsync(Guid userId, ChallengePurpose purpose, CancellationToken cancellationToken) =>
        db.VerificationChallenges
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task RevokePendingAsync(Guid userId, ChallengePurpose? purpose, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.VerificationChallenges
            .Where(c => c.UserId == userId && c.Status == ChallengeStatus.Pending && (purpose == null || c.Purpose == purpose))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(c => c.Status, ChallengeStatus.Revoked)
                    .SetProperty(c => c.RevokedAt, now),
                cancellationToken);

    public void Add(VerificationChallenge challenge) => db.VerificationChallenges.Add(challenge);
}

internal sealed class UserAddressRepository(AccountsDbContext db) : IUserAddressRepository
{
    public async Task<PagedResult<UserAddress>> ListAsync(Guid userId, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        var query = db.UserAddresses.AsNoTracking().Where(a => a.UserId == userId);
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(a => a.IsDefault)
            .ThenBy(a => a.CreatedAt)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return new PagedResult<UserAddress>(items, page.Page, page.PageSize, total);
    }

    public Task<UserAddress?> GetAsync(Guid userId, Guid addressId, CancellationToken cancellationToken) =>
        db.UserAddresses.SingleOrDefaultAsync(a => a.Id == addressId && a.UserId == userId, cancellationToken);

    public Task<bool> AnyAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserAddresses.AnyAsync(a => a.UserId == userId, cancellationToken);

    public Task ClearDefaultAsync(Guid userId, Guid exceptAddressId, CancellationToken cancellationToken) =>
        db.UserAddresses
            .Where(a => a.UserId == userId && a.IsDefault && a.Id != exceptAddressId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.IsDefault, false), cancellationToken);

    public Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken) =>
        db.UserAddresses.Where(a => a.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    public void Add(UserAddress address) => db.UserAddresses.Add(address);

    public void Remove(UserAddress address) => db.UserAddresses.Remove(address);
}
