using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OnlineShop.Modules.Catalog.Application;
using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Brands;
using OnlineShop.Modules.Catalog.Application.Categories;
using OnlineShop.Modules.Catalog.Application.Media;
using OnlineShop.Modules.Catalog.Application.Products;

namespace OnlineShop.Modules.Catalog.Infrastructure.Seeding;

/// <summary>
/// Development-only demo catalog (fictional brands/products, Unsplash photos). Runs once at startup when the
/// environment is Development and <c>Catalog:DemoSeed:Enabled</c> is true. Idempotent by slug, and it goes
/// through the Application use cases so every Catalog rule applies. Requires the Catalog migration.
/// </summary>
internal sealed partial class CatalogDemoSeeder(
    IServiceScopeFactory scopes,
    IHostEnvironment environment,
    CatalogOptions options,
    ILogger<CatalogDemoSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment() || !options.DemoSeed.Enabled)
        {
            return;
        }

        try
        {
            await SeedAsync(cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A failed demo seed must not stop the development host.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogSeedFailed(logger, exception);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SeedAsync(CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var services = scope.ServiceProvider;
            var brandRepository = services.GetRequiredService<IBrandRepository>();
            var brandAdmin = services.GetRequiredService<BrandAdminService>();
            var categoryAdmin = services.GetRequiredService<CategoryAdminService>();
            var queries = services.GetRequiredService<ICatalogQueries>();

            var brandIds = new Dictionary<string, Guid>();
            foreach (var (slug, name) in DemoCatalog.Brands)
            {
                var existing = await brandRepository.GetBySlugAsync(slug, cancellationToken).ConfigureAwait(false);
                brandIds[slug] = existing?.Id
                    ?? Require(await brandAdmin.CreateAsync(new BrandInput(name, slug), cancellationToken).ConfigureAwait(false)).BrandId;
            }

            var categoryIds = (await categoryAdmin.ListAsync(cancellationToken).ConfigureAwait(false)).ToDictionary(c => c.Slug, c => c.CategoryId);
            foreach (var (slug, name, parentSlug, order) in DemoCatalog.Categories)
            {
                if (!categoryIds.ContainsKey(slug))
                {
                    var parent = parentSlug is null ? (Guid?)null : categoryIds[parentSlug];
                    var created = await categoryAdmin.CreateAsync(new CategoryInput(parent, name, slug, null, order), cancellationToken)
                        .ConfigureAwait(false);
                    categoryIds[slug] = Require(created).CategoryId;
                }
            }

            var seeded = 0;
            foreach (var product in DemoCatalog.Products)
            {
                if (await queries.GetProductBySlugAsync(product.Slug, cancellationToken).ConfigureAwait(false) is null)
                {
                    await SeedProductAsync(services, product, brandIds, categoryIds, cancellationToken).ConfigureAwait(false);
                    seeded++;
                }
            }

            LogSeeded(logger, seeded);
        }
    }

    private async Task SeedProductAsync(
        IServiceProvider services,
        DemoProduct demo,
        Dictionary<string, Guid> brandIds,
        Dictionary<string, Guid> categoryIds,
        CancellationToken cancellationToken)
    {
        var productAdmin = services.GetRequiredService<ProductAdminService>();
        var variantAdmin = services.GetRequiredService<VariantAdminService>();
        var mediaAdmin = services.GetRequiredService<MediaAdminService>();

        var product = Require(await productAdmin.CreateAsync(
            new ProductInput(
                demo.Type,
                brandIds[demo.Brand],
                demo.Name,
                demo.Slug,
                demo.Description,
                demo.ModelName,
                null,
                JsonDocument.Parse(demo.Specifications).RootElement.Clone(),
                demo.Categories.Select(c => categoryIds[c]).ToList()),
            cancellationToken).ConfigureAwait(false));

        foreach (var variant in demo.Variants)
        {
            var created = Require(await variantAdmin.CreateAsync(
                product.ProductId,
                new VariantInput(variant.Sku, variant.DisplayName, JsonDocument.Parse(variant.Options).RootElement.Clone(), variant.Price, null),
                cancellationToken).ConfigureAwait(false));
            Require(await variantAdmin.ActivateAsync(product.ProductId, created.VariantId, cancellationToken).ConfigureAwait(false));
        }

        var media = await mediaAdmin.AddAsync(
            product.ProductId, new MediaInput(demo.PhotoId, null, demo.Name, 0, IsPrimary: true), cancellationToken).ConfigureAwait(false);
        if (!media.IsSuccess)
        {
            LogMediaSkipped(logger, demo.Slug, media.Error!.Code);
        }

        Require(await productAdmin.PublishAsync(product.ProductId, cancellationToken).ConfigureAwait(false));
    }

    private static T Require<T>(Application.Common.Result<T> result) =>
        result.IsSuccess ? result.Value : throw new InvalidOperationException($"Demo seed step failed: {result.Error!.Code} {result.Error.Message}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Catalog demo seed finished; {Count} product(s) added.")]
    private static partial void LogSeeded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Catalog demo seed: image for {Slug} skipped ({Code}).")]
    private static partial void LogMediaSkipped(ILogger logger, string slug, string code);

    [LoggerMessage(Level = LogLevel.Error, Message = "Catalog demo seed failed.")]
    private static partial void LogSeedFailed(ILogger logger, Exception exception);
}
