using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using OnlineShop.BuildingBlocks.Infrastructure.Persistence;

namespace OnlineShop.IntegrationTesting;

/// <summary>
/// Creates a dedicated, disposable database (<c>online_shop_test_&lt;guid&gt;</c>) on the developer's
/// PostgreSQL server, applies the given modules' migrations, and drops it afterwards. The server
/// connection comes from <c>ONLINESHOP_TEST_DB</c> or the API's User Secrets
/// (<c>ConnectionStrings:DefaultConnection</c>) with the database name replaced, so the developer's
/// own database is never touched. The connection string is never printed.
/// </summary>
public sealed class TestDatabase
{
    private const string ApiUserSecretsId = "ee9c7864-03f4-47ef-afc7-d69379820d65";
    private const string NamePrefix = "online_shop_test_";

    private readonly string maintenanceConnectionString;

    private TestDatabase(string maintenanceConnectionString, string databaseName, string connectionString)
    {
        this.maintenanceConnectionString = maintenanceConnectionString;
        DatabaseName = databaseName;
        ConnectionString = connectionString;
    }

    public string DatabaseName { get; }

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync(params ModuleMigration[] migrations)
    {
        var server = Environment.GetEnvironmentVariable("ONLINESHOP_TEST_DB")
            ?? new ConfigurationBuilder().AddUserSecrets(ApiUserSecretsId).Build().GetConnectionString(PostgreSqlOptions.ConnectionStringName)
            ?? throw new InvalidOperationException(
                "PostgreSQL integration tests need a server connection: set ConnectionStrings:DefaultConnection in the API's User Secrets or ONLINESHOP_TEST_DB.");

        var builder = new NpgsqlConnectionStringBuilder(server) { Database = "postgres", Pooling = false };
        var maintenance = builder.ConnectionString;
        var name = NamePrefix + Guid.NewGuid().ToString("N");

        await using (var connection = new NpgsqlConnection(maintenance))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
            await create.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        builder.Database = name;
        builder.Pooling = true;
        var database = new TestDatabase(maintenance, name, builder.ConnectionString);

        foreach (var migration in migrations)
        {
            await using var context = migration.CreateContext(database.ConnectionString);
            await context.Database.MigrateAsync().ConfigureAwait(false);
        }

        return database;
    }

    /// <summary>Drops only the database this fixture created.</summary>
    public async Task DropAsync()
    {
        if (!DatabaseName.StartsWith(NamePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to drop a database this fixture did not create.");
        }

        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(maintenanceConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE)", connection);
        await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    public async Task<T?> ScalarAsync<T>(string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        }

        var result = await command.ExecuteScalarAsync().ConfigureAwait(false);
        return result is null or DBNull ? default : (T)result;
    }

    public async Task<int> ExecuteAsync(string sql, params object[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        }

        return await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}

/// <summary>How to build one module's DbContext (with its own migrations history table) for migration.</summary>
public sealed record ModuleMigration(Func<string, DbContext> CreateContext)
{
    public static ModuleMigration For<TContext>(string schema, Func<DbContextOptions<TContext>, TContext> create)
        where TContext : DbContext =>
        new(connectionString => create(new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(PersistenceExtensions.MigrationsHistoryTable, schema))
            .Options));
}
