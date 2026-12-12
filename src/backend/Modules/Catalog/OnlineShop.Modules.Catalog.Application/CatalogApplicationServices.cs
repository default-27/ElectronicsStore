using OnlineShop.Modules.Catalog.Application.Brands;
using OnlineShop.Modules.Catalog.Application.Browse;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Media;
using OnlineShop.Modules.Catalog.Application.Products;
using OnlineShop.Modules.Catalog.Application.Purchase;

namespace OnlineShop.Modules.Catalog.Application;

/// <summary>Use-case types registered (scoped) by the composition root.</summary>
public static class CatalogApplicationServices
{
    public static IReadOnlyList<Type> UseCaseTypes { get; } =
    [
        typeof(BrandAdminService),
        typeof(CategoryAdminService),
        typeof(ProductAdminService),
        typeof(VariantAdminService),
        typeof(MediaAdminService),
        typeof(CatalogBrowseService),
        typeof(VariantPurchaseSnapshotService),
    ];
}
