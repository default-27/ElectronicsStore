using System.ComponentModel.DataAnnotations;

namespace OnlineShop.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// The single PostgreSQL database shared by all modules (each module owns its own schema).
/// Read from <c>ConnectionStrings:DefaultConnection</c>; the value comes from User Secrets or
/// environment configuration, never from a committed file.
/// </summary>
public sealed class PostgreSqlOptions
{
    public const string ConnectionStringName = "DefaultConnection";

    [Required(ErrorMessage = "ConnectionStrings:DefaultConnection is not configured. Set it with .NET User Secrets.")]
    public string ConnectionString { get; set; } = string.Empty;
}
