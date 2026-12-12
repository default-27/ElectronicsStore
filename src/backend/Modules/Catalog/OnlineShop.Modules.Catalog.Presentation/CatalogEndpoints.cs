using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OnlineShop.Modules.Catalog.Application.Brands;
using OnlineShop.Modules.Catalog.Application.Browse;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Application.Media;
using OnlineShop.Modules.Catalog.Application.Products;
using OnlineShop.Modules.Catalog.Presentation.Http;
using OnlineShop.Modules.Catalog.Presentation.Security;

namespace OnlineShop.Modules.Catalog.Presentation;

/// <summary>
/// Catalog HTTP API under <c>/api/catalog</c>: anonymous storefront reads and <c>/admin</c> operations for the
/// <c>ADMIN</c> role. Endpoints map HTTP to use cases only.
/// </summary>
public static class CatalogEndpoints
{
    /// <summary>Authorization policy name registered by Accounts (requires the ADMIN role).</summary>
    public const string AdminPolicy = "Admin";

    private const string SpecificationPrefix = "spec.";
    private const string OptionPrefix = "opt.";

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder api)
    {
        var catalog = api.MapGroup("/catalog").WithTags("Catalog").AddEndpointFilter<CatalogCsrfProtectionFilter>();
        MapStorefront(catalog);

        var admin = catalog.MapGroup("/admin").RequireAuthorization(AdminPolicy).WithTags("Catalog administration");
        MapBrands(admin.MapGroup("/brands"));
        MapCategories(admin.MapGroup("/categories"));
        MapProducts(admin.MapGroup("/products"));
        MapVariants(admin.MapGroup("/products/{productId:guid}/variants"));
        MapMedia(admin.MapGroup("/products/{productId:guid}/media"));
        return api;
    }

    private static void MapStorefront(RouteGroupBuilder catalog)
    {
        catalog.MapGet("/categories", async (CatalogBrowseService browse, CancellationToken ct) =>
            TypedResults.Ok(await browse.GetCategoryTreeAsync(ct)));

        catalog.MapGet("/brands", async (int? page, int? pageSize, CatalogBrowseService browse, CancellationToken ct) =>
            TypedResults.Ok(await browse.ListBrandsAsync(new PageRequest(page, pageSize), ct)));

        catalog.MapGet("/product-types", () => TypedResults.Ok(CatalogBrowseService.GetProductTypes()));

        catalog.MapGet("/products", async (
                HttpRequest request,
                string? q,
                string? category,
                string? brand,
                string? type,
                decimal? minPrice,
                decimal? maxPrice,
                string? sort,
                int? page,
                int? pageSize,
                CatalogBrowseService browse,
                CancellationToken ct) =>
            {
                var input = new ProductSearchInput(
                    q, category, brand, type, minPrice, maxPrice, Prefixed(request, SpecificationPrefix), Prefixed(request, OptionPrefix), sort);
                return (await browse.SearchAsync(input, new PageRequest(page, pageSize), ct)).ToOk();
            });

        catalog.MapGet("/products/{slug}", async (string slug, string? via, CatalogBrowseService browse, CancellationToken ct) =>
            (await browse.GetProductAsync(slug, via, ct)).ToOk());
    }

    private static void MapBrands(RouteGroupBuilder brands)
    {
        brands.MapGet(string.Empty, async (bool? includeArchived, int? page, int? pageSize, BrandAdminService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(includeArchived ?? true, new PageRequest(page, pageSize), ct)));

        brands.MapGet("/{brandId:guid}", async (Guid brandId, BrandAdminService service, CancellationToken ct) =>
            (await service.GetAsync(brandId, ct)).ToOk());

        brands.MapPost(string.Empty, async (BrandRequest request, BrandAdminService service, CancellationToken ct) =>
            (await service.CreateAsync(new BrandInput(request.Name, request.Slug), ct))
                .ToHttp(brand => TypedResults.Created($"/api/catalog/admin/brands/{brand.BrandId}", brand)));

        brands.MapPut("/{brandId:guid}", async (Guid brandId, BrandRequest request, BrandAdminService service, CancellationToken ct) =>
            (await service.UpdateAsync(brandId, new BrandInput(request.Name, request.Slug), ct)).ToOk());

        brands.MapPost("/{brandId:guid}/archive", async (Guid brandId, BrandAdminService service, CancellationToken ct) =>
            (await service.ArchiveAsync(brandId, ct)).ToOk());

        brands.MapPost("/{brandId:guid}/restore", async (Guid brandId, BrandAdminService service, CancellationToken ct) =>
            (await service.RestoreAsync(brandId, ct)).ToOk());
    }

    private static void MapCategories(RouteGroupBuilder categories)
    {
        categories.MapGet(string.Empty, async (CategoryAdminService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));

        categories.MapPost(string.Empty, async (CategoryRequest request, CategoryAdminService service, CancellationToken ct) =>
            (await service.CreateAsync(ToInput(request), ct))
                .ToHttp(category => TypedResults.Created($"/api/catalog/admin/categories/{category.CategoryId}", category)));

        categories.MapPut("/{categoryId:guid}", async (Guid categoryId, CategoryRequest request, CategoryAdminService service, CancellationToken ct) =>
            (await service.UpdateAsync(categoryId, ToInput(request), ct)).ToOk());

        categories.MapPost("/{categoryId:guid}/status", async (
                Guid categoryId, CategoryStatusRequest request, CategoryAdminService service, CancellationToken ct) =>
            (await service.SetStatusAsync(categoryId, request.Status, ct)).ToOk());

        static CategoryInput ToInput(CategoryRequest request) =>
            new(request.ParentCategoryId, request.Name, request.Slug, request.Description, request.DisplayOrder);
    }

    private static void MapProducts(RouteGroupBuilder products)
    {
        products.MapGet(string.Empty, async (string? q, string? status, int? page, int? pageSize, ProductAdminService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(q, status, new PageRequest(page, pageSize), ct)));

        products.MapGet("/{productId:guid}", async (Guid productId, ProductAdminService service, CancellationToken ct) =>
            (await service.GetAsync(productId, ct)).ToOk());

        products.MapPost(string.Empty, async (ProductRequest request, ProductAdminService service, CancellationToken ct) =>
            (await service.CreateAsync(ToInput(request), ct))
                .ToHttp(product => TypedResults.Created($"/api/catalog/admin/products/{product.ProductId}", product)));

        products.MapPut("/{productId:guid}", async (Guid productId, ProductRequest request, ProductAdminService service, CancellationToken ct) =>
            (await service.UpdateAsync(productId, ToInput(request), ct)).ToOk());

        products.MapPost("/{productId:guid}/publish", async (Guid productId, ProductAdminService service, CancellationToken ct) =>
            (await service.PublishAsync(productId, ct)).ToOk());

        products.MapPost("/{productId:guid}/archive", async (Guid productId, ProductAdminService service, CancellationToken ct) =>
            (await service.ArchiveAsync(productId, ct)).ToOk());

        static ProductInput ToInput(ProductRequest request) => new(
            request.ProductTypeCode,
            request.BrandId,
            request.Name,
            request.Slug,
            request.Description,
            request.ModelName,
            request.ModelNumber,
            request.Specifications,
            request.CategoryIds);
    }

    private static void MapVariants(RouteGroupBuilder variants)
    {
        variants.MapPost(string.Empty, async (Guid productId, VariantRequest request, VariantAdminService service, CancellationToken ct) =>
            (await service.CreateAsync(productId, ToInput(request), ct))
                .ToHttp(variant => TypedResults.Created($"/api/catalog/admin/products/{productId}/variants/{variant.VariantId}", variant)));

        variants.MapPut("/{variantId:guid}", async (
                Guid productId, Guid variantId, VariantRequest request, VariantAdminService service, CancellationToken ct) =>
            (await service.UpdateAsync(productId, variantId, ToInput(request), ct)).ToOk());

        variants.MapPost("/{variantId:guid}/activate", async (Guid productId, Guid variantId, VariantAdminService service, CancellationToken ct) =>
            (await service.ActivateAsync(productId, variantId, ct)).ToOk());

        variants.MapPost("/{variantId:guid}/archive", async (Guid productId, Guid variantId, VariantAdminService service, CancellationToken ct) =>
            (await service.ArchiveAsync(productId, variantId, ct)).ToOk());

        static VariantInput ToInput(VariantRequest request) =>
            new(request.Sku, request.DisplayName, request.OptionValues, request.Price, request.MaxPerCheckoutQuantity);
    }

    private static void MapMedia(RouteGroupBuilder media)
    {
        media.MapGet(string.Empty, async (Guid productId, MediaAdminService service, CancellationToken ct) =>
            (await service.ListAsync(productId, ct)).ToOk());

        media.MapPost(string.Empty, async (Guid productId, MediaRequest request, MediaAdminService service, CancellationToken ct) =>
            (await service.AddAsync(
                    productId,
                    new MediaInput(request.SourceReference, request.VariantId, request.AltText, request.DisplayOrder, request.IsPrimary ?? false),
                    ct))
                .ToHttp(item => TypedResults.Created($"/api/catalog/admin/products/{productId}/media/{item.MediaId}", item)));

        media.MapPut("/{mediaId:guid}", async (
                Guid productId, Guid mediaId, MediaDetailsRequest request, MediaAdminService service, CancellationToken ct) =>
            (await service.UpdateDetailsAsync(productId, mediaId, new MediaDetailsInput(request.AltText, request.DisplayOrder), ct)).ToOk());

        media.MapPost("/{mediaId:guid}/primary", async (Guid productId, Guid mediaId, MediaAdminService service, CancellationToken ct) =>
            (await service.SetPrimaryAsync(productId, mediaId, ct)).ToOk());

        media.MapPost("/{mediaId:guid}/retry", async (Guid productId, Guid mediaId, MediaAdminService service, CancellationToken ct) =>
            (await service.RetryAsync(productId, mediaId, ct)).ToOk());

        media.MapDelete("/{mediaId:guid}", async (Guid productId, Guid mediaId, MediaAdminService service, CancellationToken ct) =>
            (await service.DeleteAsync(productId, mediaId, ct)).ToOk());
    }

    /// <summary>Collects <c>spec.key=value</c> / <c>opt.key=value</c> query parameters (last value wins).</summary>
    private static Dictionary<string, string> Prefixed(HttpRequest request, string prefix) =>
        request.Query
            .Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal) && pair.Key.Length > prefix.Length)
            .ToDictionary(pair => pair.Key[prefix.Length..], pair => pair.Value.LastOrDefault() ?? string.Empty, StringComparer.Ordinal);
}
