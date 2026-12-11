using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Sessions;

namespace OnlineShop.Modules.Accounts.Application.Sessions;

public sealed record SessionSummary(
    Guid SessionId,
    string? DeviceName,
    string? UserAgent,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset ExpiresAt,
    bool IsCurrent);

/// <summary>Device session listing and independent revocation (FR-AUTH-025/029).</summary>
public sealed class SessionService(
    IUserSessionRepository sessions,
    IAccountsUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<PagedResult<SessionSummary>> ListAsync(Guid userId, Guid currentSessionId, PageRequest page, CancellationToken cancellationToken)
    {
        var result = await sessions.ListActiveAsync(userId, clock.GetUtcNow(), page, cancellationToken).ConfigureAwait(false);
        return new PagedResult<SessionSummary>(
            result.Items
                .Select(s => new SessionSummary(s.Id, s.DeviceName, s.UserAgent, s.CreatedAt, s.LastUsedAt, s.ExpiresAt, s.Id == currentSessionId))
                .ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount);
    }

    /// <summary>Revokes one of the user's own device sessions. Another user's session is reported as not found.</summary>
    public Task<Result> RevokeAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            var session = await sessions.GetByIdForUpdateAsync(sessionId, cancellationToken).ConfigureAwait(false);
            if (session is null || session.UserId != userId)
            {
                return AccountsErrors.SessionNotFound;
            }

            session.Revoke(SessionRevokeReasons.RevokedByUser, clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });
}
