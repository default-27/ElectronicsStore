using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace OnlineShop.BuildingBlocks.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    /// <summary>EF Core migrations history table, created inside each module's schema.</summary>
    public const string MigrationsHistoryTable = "__ef_migrations_history";

    /// <summary>Tag used by readiness health checks.</summary>
    public const string ReadyTag = "ready";

    /// <summary>
    /// Registers the validated connection string, one shared <see cref="NpgsqlDataSource"/>
    /// and a PostgreSQL readiness check. Creates no schemas or tables.
    /// </summary>
    public static IServiceCollection AddPostgreSql(this IServiceCollection services)
    {
        services
            .AddOptions<PostgreSqlOptions>()
            .Configure<IConfiguration>((options, configuration) =>
                options.ConnectionString =
                    configuration.GetConnectionString(PostgreSqlOptions.ConnectionStringName) ?? string.Empty)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<PostgreSqlOptions>>().Value;
            return new NpgsqlDataSourceBuilder(options.ConnectionString).Build();
        });

        services
            .AddHealthChecks()
            .AddCheck<PostgreSqlHealthCheck>("postgresql", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(5));

        return services;
    }

    /// <summary>
    /// Extension point for feature phases: registers a module-owned DbContext on the shared
    /// data source, with its migrations history table and migrations assembly scoped to the module.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, string schema) where TContext : DbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        services.AddDbContext<TContext>((provider, options) =>
            options.UseNpgsql(
                provider.GetRequiredService<NpgsqlDataSource>(), (npgsql) => {
                    npgsql
                        .MigrationsHistoryTable(MigrationsHistoryTable, schema)
                        .MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
                }
            ));

        return services;
    }
}