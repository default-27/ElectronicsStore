using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence;

internal sealed class CatalogUnitOfWork(CatalogDbContext db) : ICatalogUnitOfWork
{
    /// <summary>
    /// Starts a transaction with an empty change tracker, so every locked read inside it materializes the
    /// current row instead of an identity-resolved instance loaded earlier in the scope.
    /// </summary>
    public async Task<ICatalogTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        return new Transaction(await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false));
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgres)
        {
            throw new UniqueConstraintViolationException(postgres.ConstraintName, exception);
        }
    }

    /// <summary>Disposing without <see cref="CommitAsync"/> rolls the transaction back.</summary>
    private sealed class Transaction(IDbContextTransaction transaction) : ICatalogTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
