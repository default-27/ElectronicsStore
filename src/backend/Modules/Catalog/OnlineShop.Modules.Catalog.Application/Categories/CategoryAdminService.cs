using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Categories;

namespace OnlineShop.Modules.Catalog.Application.Categories;

public sealed record CategoryInput(Guid? ParentCategoryId, string? Name, string? Slug, string? Description, int? DisplayOrder);

public sealed record CategoryView(
    Guid CategoryId,
    Guid? ParentCategoryId,
    string Name,
    string Slug,
    string? Description,
    int DisplayOrder,
    string Status,
    int ProductCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static CategoryView From(CategoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new CategoryView(
            row.Id, row.ParentCategoryId, row.Name, row.Slug, row.Description, row.DisplayOrder, row.Status,
            row.PublishedProductCount, row.CreatedAt, row.UpdatedAt);
    }

    public static CategoryView From(Category category, int productCount)
    {
        ArgumentNullException.ThrowIfNull(category);
        return new CategoryView(
            category.Id, category.ParentCategoryId, category.Name, category.Slug, category.Description, category.DisplayOrder,
            CategoryStatusCodes.ToCode(category.Status), productCount, category.CreatedAt, category.UpdatedAt);
    }
}

/// <summary>
/// Category administration (FR-ADMIN-PROD-006). Parent changes take the hierarchy lock and check the new
/// parent's ancestor chain, so concurrent moves cannot create a cycle.
/// </summary>
public sealed class CategoryAdminService(
    ICategoryRepository categories,
    ICategoryHierarchyLock hierarchyLock,
    ICatalogQueries queries,
    ICatalogUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <summary>All categories, every status, in tree order (parents before children).</summary>
    public async Task<IReadOnlyList<CategoryView>> ListAsync(CancellationToken cancellationToken)
    {
        var tree = new CategoryTree(await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false));
        var ordered = new List<CategoryView>();
        void Visit(Guid? parentId)
        {
            foreach (var child in tree.ChildrenOf(parentId))
            {
                ordered.Add(CategoryView.From(child));
                Visit(child.Id);
            }
        }

        Visit(null);
        return ordered;
    }

    public Task<Result<CategoryView>> CreateAsync(CategoryInput input, CancellationToken cancellationToken) =>
        UseCase.Run<CategoryView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var now = clock.GetUtcNow();
            if (input.ParentCategoryId is { } parentId
                && (await categories.GetSelfAndAncestorIdsAsync(parentId, cancellationToken).ConfigureAwait(false)).Count == 0)
            {
                return CatalogErrors.ParentCategoryNotFound;
            }

            var category = Category.Create(
                Guid.CreateVersion7(now), input.ParentCategoryId, input.Name, input.Slug, input.Description, input.DisplayOrder ?? 0, now);
            categories.Add(category);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return CategoryView.From(category, 0);
        });

    public Task<Result<CategoryView>> UpdateAsync(Guid categoryId, CategoryInput input, CancellationToken cancellationToken) =>
        UseCase.Run<CategoryView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var now = clock.GetUtcNow();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await hierarchyLock.AcquireAsync(cancellationToken).ConfigureAwait(false);
            if (await categories.GetByIdForUpdateAsync(categoryId, cancellationToken).ConfigureAwait(false) is not { } category)
            {
                return CatalogErrors.CategoryNotFound;
            }

            if (input.ParentCategoryId != category.ParentCategoryId)
            {
                if (input.ParentCategoryId is { } parentId)
                {
                    var chain = await categories.GetSelfAndAncestorIdsAsync(parentId, cancellationToken).ConfigureAwait(false);
                    if (chain.Count == 0)
                    {
                        return CatalogErrors.ParentCategoryNotFound;
                    }

                    if (chain.Contains(categoryId))
                    {
                        return CatalogErrors.CategoryCycle;
                    }
                }

                category.MoveTo(input.ParentCategoryId, now);
            }

            category.Update(input.Name, input.Slug, input.Description, input.DisplayOrder ?? category.DisplayOrder, now);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return await ViewAsync(category, cancellationToken).ConfigureAwait(false);
        });

    public Task<Result<CategoryView>> SetStatusAsync(Guid categoryId, string? status, CancellationToken cancellationToken) =>
        UseCase.Run<CategoryView>(async () =>
        {
            if (!CategoryStatusCodes.TryFromCode(status, out var newStatus))
            {
                return CatalogErrors.CategoryStatusInvalid;
            }

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await categories.GetByIdForUpdateAsync(categoryId, cancellationToken).ConfigureAwait(false) is not { } category)
            {
                return CatalogErrors.CategoryNotFound;
            }

            category.SetStatus(newStatus, clock.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return await ViewAsync(category, cancellationToken).ConfigureAwait(false);
        });

    private async Task<CategoryView> ViewAsync(Category category, CancellationToken cancellationToken)
    {
        var rows = await queries.GetCategoriesAsync(cancellationToken).ConfigureAwait(false);
        return CategoryView.From(category, rows.FirstOrDefault(r => r.Id == category.Id)?.PublishedProductCount ?? 0);
    }
}
