using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Addresses;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Application.Abstractions;

// Ports implemented by Accounts.Infrastructure. "ForUpdate" methods take a PostgreSQL row lock
// (SELECT ... FOR UPDATE) and must run inside a transaction. Lock order: user row, then session/challenge rows.

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<User?> GetByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken);
    Task<User?> GetByEmailAsync(string emailNormalized, CancellationToken cancellationToken);
    Task<User?> GetByEmailForUpdateAsync(string emailNormalized, CancellationToken cancellationToken);
    Task<bool> EmailInUseAsync(string emailNormalized, CancellationToken cancellationToken);
    Task<bool> PhoneInUseAsync(string phoneE164, Guid? exceptUserId, CancellationToken cancellationToken);
    void Add(User user);
}

public interface IUserSessionRepository
{
    Task<UserSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<UserSession?> GetByIdForUpdateAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<PagedResult<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, PageRequest page, CancellationToken cancellationToken);

    /// <summary>Revokes every unrevoked session of the user in one statement; returns the number revoked.</summary>
    Task<int> RevokeAllAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(UserSession session);
}

public interface IVerificationChallengeRepository
{
    Task<VerificationChallenge?> GetPendingForUpdateAsync(Guid userId, ChallengePurpose purpose, CancellationToken cancellationToken);

    Task<VerificationChallenge?> GetLatestAsync(Guid userId, ChallengePurpose purpose, CancellationToken cancellationToken);

    /// <summary>Revokes pending challenges (of one purpose, or all when null) in one statement.</summary>
    Task RevokePendingAsync(Guid userId, ChallengePurpose? purpose, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(VerificationChallenge challenge);
}

public interface IUserAddressRepository
{
    Task<PagedResult<UserAddress>> ListAsync(Guid userId, PageRequest page, CancellationToken cancellationToken);

    Task<UserAddress?> GetAsync(Guid userId, Guid addressId, CancellationToken cancellationToken);

    Task<bool> AnyAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Clears the default flag on the user's other addresses in one statement.</summary>
    Task ClearDefaultAsync(Guid userId, Guid exceptAddressId, CancellationToken cancellationToken);

    Task DeleteAllAsync(Guid userId, CancellationToken cancellationToken);

    void Add(UserAddress address);

    void Remove(UserAddress address);
}

public interface IAccountsTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}

public interface IAccountsUnitOfWork
{
    Task<IAccountsTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>Saves tracked changes and outbox messages. Throws <see cref="UniqueConstraintViolationException"/> on unique violations.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Publishes messages through the Accounts Bus Outbox: they are stored with the next save and sent after commit.</summary>
public interface IAccountsMessagePublisher
{
    Task PublishAsync<T>(T message, CancellationToken cancellationToken)
        where T : class;
}

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);

    /// <summary>A hash no password can match (deleted accounts).</summary>
    string CreateUnusableHash();
}

public interface ISecretHasher
{
    string HashSessionSecret(string secret);

    bool SessionSecretMatches(string storedHash, string secret);

    string HashChallengeToken(Guid userId, ChallengePurpose purpose, string token);

    bool ChallengeTokenMatches(string storedHash, Guid userId, ChallengePurpose purpose, string token);
}

public interface ISecretGenerator
{
    /// <summary>256-bit random device-session secret.</summary>
    string NewSessionSecret();

    /// <summary>Random numeric code, e.g. a 6-digit email verification code.</summary>
    string NewNumericCode(int digits);

    /// <summary>256-bit random URL-safe token (password reset).</summary>
    string NewUrlToken();
}
