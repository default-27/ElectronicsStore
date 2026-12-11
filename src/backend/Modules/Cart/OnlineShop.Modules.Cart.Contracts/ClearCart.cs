namespace OnlineShop.Modules.Cart.Contracts;

/// <summary>
/// Command: clear the customer's shared cart. Sent by Accounts on logout, logout-all and
/// account deletion. Idempotent: clearing an empty or missing cart is a no-op.
/// </summary>
public sealed record ClearCart(Guid UserId, string Reason, DateTimeOffset RequestedAt);

public static class ClearCartReasons
{
    public const string Logout = "LOGOUT";
    public const string LogoutAll = "LOGOUT_ALL";
    public const string AccountDeleted = "ACCOUNT_DELETED";
}
