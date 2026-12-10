using OnlineShop.BuildingBlocks.Infrastructure.Modules;
using OnlineShop.Modules.Accounts.Infrastructure;
using OnlineShop.Modules.Catalog.Infrastructure;
using OnlineShop.Modules.Inventory.Infrastructure;
using OnlineShop.Modules.Cart.Infrastructure;
using OnlineShop.Modules.Checkout.Infrastructure;
using OnlineShop.Modules.Orders.Infrastructure;
using OnlineShop.Modules.Payments.Infrastructure;
using OnlineShop.Modules.Promotions.Infrastructure;
using OnlineShop.Modules.Rewards.Infrastructure;
using OnlineShop.Modules.Reviews.Infrastructure;
using OnlineShop.Modules.Notifications.Infrastructure;

namespace OnlineShop.Api.Platform;

/// <summary>The explicit list of business modules hosted by this API (no Admin module).</summary>
public static class ModuleCatalog
{
    public static IReadOnlyList<IModule> All { get; } =
    [
        new AccountsModule(),
        new CatalogModule(),
        new InventoryModule(),
        new CartModule(),
        new CheckoutModule(),
        new OrdersModule(),
        new PaymentsModule(),
        new PromotionsModule(),
        new RewardsModule(),
        new ReviewsModule(),
        new NotificationsModule(),
    ];
}
