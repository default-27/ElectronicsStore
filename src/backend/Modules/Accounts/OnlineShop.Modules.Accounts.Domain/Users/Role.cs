namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>Authorization role. CUSTOMER and ADMIN are seeded with fixed identifiers.</summary>
public sealed class Role
{
    public const string CustomerCode = "CUSTOMER";
    public const string AdminCode = "ADMIN";

    public static readonly Guid CustomerId = new("0193a1f0-0000-7000-8000-000000000001");
    public static readonly Guid AdminId = new("0193a1f0-0000-7000-8000-000000000002");

    public Role(Guid id, string code, string name)
    {
        Id = id;
        Code = code;
        Name = name;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public static IReadOnlyList<Role> Seeded { get; } =
    [
        new(CustomerId, CustomerCode, "Customer"),
        new(AdminId, AdminCode, "Administrator"),
    ];

    public static Role? FindByCode(string? code) =>
        Seeded.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));

    public static string CodeOf(Guid roleId) =>
        Seeded.FirstOrDefault(r => r.Id == roleId)?.Code
        ?? throw new InvalidOperationException($"Unknown role id {roleId}.");
}

/// <summary>Membership of a user in a role (many-to-many).</summary>
public sealed class UserRole
{
    public UserRole(Guid userId, Guid roleId, DateTimeOffset createdAt)
    {
        UserId = userId;
        RoleId = roleId;
        CreatedAt = createdAt;
    }

    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
