using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace OnlineShop.BuildingBlocks.Infrastructure.Persistence;

internal sealed class PostgreSqlHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            // Deliberately omit exception details: they can include host or user names.
            return new HealthCheckResult(context.Registration.FailureStatus, "PostgreSQL is unreachable.");
        }
    }
}
