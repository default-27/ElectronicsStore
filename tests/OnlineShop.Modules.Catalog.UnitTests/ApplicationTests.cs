using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Browse;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Application.Purchase;
using OnlineShop.Modules.Catalog.Contracts;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;
using OnlineShop.Modules.Catalog.Infrastructure.Media;

namespace OnlineShop.Modules.Catalog.UnitTests;

public sealed class ApplicationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Electronics = Guid.CreateVersion7();
    private static readonly Guid Audio = Guid.CreateVersion7();
    private static readonly Guid Headphones = Guid.CreateVersion7();
    private static readonly Guid Hidden = Guid.CreateVersion7();
    private static readonly Guid UnderHidden = Guid.CreateVersion7();

    private static CategoryRow Row(Guid id, Guid? parent, string slug, string status = "ACTIVE") =>
        new(id, parent, slug, slug, null, 0, status, 0, Now, Now);

    private static readonly IReadOnlyList<CategoryRow> Rows =
    [
        Row(Electronics, null, "electronics"),
        Row(Audio, Electronics, "audio"),
        Row(Headphones, Audio, "headphones"),
        Row(Hidden, Electronics, "hidden", "HIDDEN"),
        Row(UnderHidden, Hidden, "under-hidden"),
    ];

    [Fact] // FR-CAT-007
    public void Category_tree_computes_subtrees_paths_and_ancestors()
    {
        var tree = new CategoryTree(Rows);

        Assert.Equal(new[] { Audio, Headphones }.ToHashSet(), tree.SelfAndDescendants(Audio).ToHashSet());
        Assert.Equal([Electronics, Audio, Headphones], tree.PathTo(Headphones).Select(c => c.Id));
        Assert.Equal([Electronics, Audio, Headphones], tree.WithAncestors([Headphones, Audio]));
    }

    [Fact] // HIDDEN leaves navigation but stays browsable by link
    public void Hidden_categories_are_browsable_but_not_navigable()
    {
        var tree = new CategoryTree(Rows);

        Assert.False(tree.IsNavigable(UnderHidden));
        Assert.True(tree.IsBrowsable(UnderHidden));
        Assert.True(tree.IsNavigable(Headphones));
    }

    [Fact] // Checkout snapshot contract: purchasable flag, category ancestors, missing IDs
    public async Task Purchase_snapshots_report_purchasability_ancestors_and_missing_variants()
    {
        var product = Product.CreateDraft(
            Guid.CreateVersion7(), ProductTypeRegistry.Generic, null, ProductDetails.Create("Earbuds", null, null, "EB", "EB-1"), "{}", Now);
        product.Publish(true, Now);
        var active = ProductVariant.Create(Guid.CreateVersion7(), product.Id, "EB-1", null, "{}", 59m, 3, Now);
        active.Activate(Now);
        var draft = ProductVariant.Create(Guid.CreateVersion7(), product.Id, "EB-2", "Blue", """{"color":"Blue"}""", 59m, null, Now);
        var missing = Guid.CreateVersion7();

        var queries = new FakeQueries
        {
            Categories = Rows,
            PurchaseRows = [new PurchaseRow(product, active, "Kestrel", [Headphones]), new PurchaseRow(product, draft, "Kestrel", [Headphones])],
        };
        var result = await new VariantPurchaseSnapshotService(queries).GetAsync([active.Id, draft.Id, missing], TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var snapshots = result.Value;
        Assert.Equal([missing], snapshots.MissingVariantIds);
        var first = snapshots.Items.Single(i => i.VariantId == active.Id);
        Assert.True(first.IsPurchasable);
        Assert.Equal("USD", first.Currency);
        Assert.Equal(59m, first.UnitPrice);
        Assert.Equal(3, first.MaxPerCheckoutQuantity);
        Assert.Equal("Kestrel", first.BrandName);
        Assert.Equal([Electronics, Audio, Headphones], first.CategoryIds);
        Assert.False(snapshots.Items.Single(i => i.VariantId == draft.Id).IsPurchasable);
    }

    [Fact]
    public async Task Purchase_snapshot_requests_are_bounded()
    {
        var ids = Enumerable.Range(0, GetVariantPurchaseSnapshots.MaxVariants + 1).Select(_ => Guid.NewGuid()).ToList();

        var result = await new VariantPurchaseSnapshotService(new FakeQueries()).GetAsync(ids, TestContext.Current.CancellationToken);

        Assert.Equal("too_many_variants", result.Error?.Code);
    }

    private static CatalogBrowseService Browse(FakeQueries queries) =>
        new(queries, new FakeBrands(), new FakeAvailability(), new FakeStorage());

    private static ProductSearchInput Search(
        string? type = null,
        IReadOnlyDictionary<string, string>? spec = null,
        IReadOnlyDictionary<string, string>? opt = null,
        string? sort = null,
        decimal? min = null,
        decimal? max = null,
        string? q = null,
        string? category = null) =>
        new(q, category, null, type, min, max, spec, opt, sort);

    [Fact] // FR-CAT-010: attribute filters need a product type and a filterable key
    public async Task Attribute_filters_are_validated_against_the_product_type()
    {
        var queries = new FakeQueries();
        var ct = TestContext.Current.CancellationToken;
        var page = new PageRequest(1, 20);

        Assert.Equal("filter_invalid", (await Browse(queries).SearchAsync(Search(spec: new Dictionary<string, string> { ["os"] = "ios" }), page, ct)).Error?.Code);
        Assert.Equal(
            "filter_key_invalid",
            (await Browse(queries).SearchAsync(Search("LAPTOP", spec: new Dictionary<string, string> { ["cpu"] = "x" }), page, ct)).Error?.Code);

        var ok = await Browse(queries).SearchAsync(
            Search("laptop", spec: new Dictionary<string, string> { ["os"] = "WINDOWS" }, opt: new Dictionary<string, string> { ["ram_gb"] = "16", ["color"] = "Silver" }),
            page,
            ct);
        Assert.True(ok.IsSuccess);
        Assert.Equal("LAPTOP", queries.LastCriteria!.ProductTypeCode);
        Assert.Equal("""{"os":"windows"}""", queries.LastCriteria.SpecificationContainment);
        Assert.Equal("""{"color":"Silver","ram_gb":16}""", queries.LastCriteria.OptionContainment);
    }

    [Fact] // FR-CAT-012: sort defaults and validation
    public async Task Sort_defaults_to_relevance_with_a_query_and_newest_without()
    {
        var queries = new FakeQueries();
        var ct = TestContext.Current.CancellationToken;
        var page = new PageRequest(1, 20);

        Assert.Equal("relevance", (await Browse(queries).SearchAsync(Search(q: "laptop"), page, ct)).Value.Sort);
        Assert.Equal(ProductSort.Relevance, queries.LastCriteria!.Sort);
        Assert.Equal("newest", (await Browse(queries).SearchAsync(Search(), page, ct)).Value.Sort);
        Assert.Equal(ProductSort.PriceDescending, (await Browse(queries).SearchAsync(Search(sort: "PRICE_DESC"), page, ct)).IsSuccess
            ? queries.LastCriteria.Sort
            : default);
        Assert.Equal("sort_invalid", (await Browse(queries).SearchAsync(Search(sort: "random"), page, ct)).Error?.Code);
    }

    [Fact]
    public async Task Price_ranges_must_be_ordered_and_non_negative()
    {
        var ct = TestContext.Current.CancellationToken;
        var page = new PageRequest(1, 20);

        Assert.Equal("price_range_invalid", (await Browse(new FakeQueries()).SearchAsync(Search(min: 10, max: 5), page, ct)).Error?.Code);
        Assert.Equal("price_range_invalid", (await Browse(new FakeQueries()).SearchAsync(Search(min: -1), page, ct)).Error?.Code);
    }

    [Fact] // FR-CAT-007: filtering by a category includes its descendants
    public async Task Category_filters_include_descendants_and_unknown_categories_are_not_found()
    {
        var queries = new FakeQueries { Categories = Rows };
        var ct = TestContext.Current.CancellationToken;

        var result = await Browse(queries).SearchAsync(Search(category: "audio"), new PageRequest(1, 20), ct);

        Assert.Equal(new[] { Audio, Headphones }.ToHashSet(), queries.LastCriteria!.CategoryIds!.ToHashSet());
        Assert.Equal(["electronics", "audio"], result.Value.CategoryPath.Select(c => c.Slug));
        Assert.Equal(["headphones"], result.Value.Subcategories.Select(c => c.Slug));
        Assert.Equal("category_not_found", (await Browse(queries).SearchAsync(Search(category: "nope"), new PageRequest(1, 20), ct)).Error?.Code);
    }

    [Fact] // Pagination: default 20, maximum 50
    public void Page_size_defaults_to_20_and_is_capped_at_50()
    {
        Assert.Equal(20, new PageRequest(null, null).PageSize);
        Assert.Equal(50, new PageRequest(1, 500).PageSize);
        Assert.Equal(1, new PageRequest(-3, 10).Page);
    }

    [Theory]
    [InlineData("1496181133206-80ce9b88a853", "1496181133206-80ce9b88a853")]
    [InlineData(" https://images.unsplash.com/photo-1546868871-7041f2a55e12?w=400 ", "1546868871-7041f2a55e12")]
    [InlineData("http://images.unsplash.com/photo-1546868871-7041f2a55e12", null)]
    [InlineData("https://evil.example/photo-1546868871-7041f2a55e12", null)]
    [InlineData("../etc/passwd", null)]
    public void Unsplash_references_accept_only_photo_ids_and_cdn_urls(string reference, string? expected)
    {
        Assert.Equal(expected, UnsplashMediaStorage.ParsePhotoId(reference));
    }

    [Fact]
    public void Unsplash_storage_keys_are_unique_per_media_row_and_map_back_to_the_cdn()
    {
        using var http = new HttpClient();
        var storage = new UnsplashMediaStorage(http);
        var key = storage.CreateStorageKey("1546868871-7041f2a55e12", Guid.Parse("0193a1f0-0000-7000-8000-000000000009"));

        Assert.Equal("unsplash/1546868871-7041f2a55e12/0193a1f000007000800000000000000" + "9", key);
        Assert.Equal("https://images.unsplash.com/photo-1546868871-7041f2a55e12", storage.GetPublicUrl(key));
    }

    private sealed class FakeQueries : ICatalogQueries
    {
        public IReadOnlyList<CategoryRow> Categories { get; init; } = [];

        public IReadOnlyList<PurchaseRow> PurchaseRows { get; init; } = [];

        public ProductSearchCriteria? LastCriteria { get; private set; }

        public Task<IReadOnlyList<CategoryRow>> GetCategoriesAsync(CancellationToken cancellationToken) => Task.FromResult(Categories);

        public Task<PagedResult<Brand>> ListBrandsAsync(bool includeArchived, PageRequest page, CancellationToken cancellationToken) =>
            Task.FromResult(new PagedResult<Brand>([], page.Page, page.PageSize, 0));

        public Task<PagedResult<ProductSummaryRow>> SearchProductsAsync(ProductSearchCriteria criteria, PageRequest page, CancellationToken cancellationToken)
        {
            LastCriteria = criteria;
            return Task.FromResult(new PagedResult<ProductSummaryRow>([], page.Page, page.PageSize, 0));
        }

        public Task<PagedResult<AdminProductRow>> ListAdminProductsAsync(AdminProductFilter filter, PageRequest page, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ProductAggregate?> GetProductAsync(Guid productId, CancellationToken cancellationToken) => Task.FromResult<ProductAggregate?>(null);

        public Task<ProductAggregate?> GetProductBySlugAsync(string slug, CancellationToken cancellationToken) => Task.FromResult<ProductAggregate?>(null);

        public Task<IReadOnlyList<PurchaseRow>> GetPurchaseRowsAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PurchaseRow>>(PurchaseRows.Where(r => variantIds.Contains(r.Variant.Id)).ToList());
    }

    private sealed class FakeBrands : IBrandRepository
    {
        public Task<Brand?> GetByIdAsync(Guid brandId, CancellationToken cancellationToken) => Task.FromResult<Brand?>(null);

        public Task<Brand?> GetByIdForUpdateAsync(Guid brandId, CancellationToken cancellationToken) => Task.FromResult<Brand?>(null);

        public Task<Brand?> GetByIdForShareAsync(Guid brandId, CancellationToken cancellationToken) => Task.FromResult<Brand?>(null);

        public Task<Brand?> GetBySlugAsync(string slug, CancellationToken cancellationToken) => Task.FromResult<Brand?>(null);

        public void Add(Brand brand) => throw new NotSupportedException();
    }

    private sealed class FakeAvailability : IVariantAvailabilityReader
    {
        public Task<IReadOnlyDictionary<Guid, VariantAvailability>> GetAsync(IReadOnlyCollection<Guid> variantIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, VariantAvailability>>(new Dictionary<Guid, VariantAvailability>());
    }

    private sealed class FakeStorage : IProductMediaStorage
    {
        public Task<StoredObjectInfo> DescribeAsync(string sourceReference, CancellationToken cancellationToken) => throw new NotSupportedException();

        public string CreateStorageKey(string sourceReference, Guid mediaId) => $"fake/{mediaId}";

        public Task EnsureStoredAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;

        public string GetPublicUrl(string storageKey) => $"https://cdn.test/{storageKey}";
    }
}
