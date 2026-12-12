using OnlineShop.Modules.Catalog.Application.Abstractions;
using OnlineShop.Modules.Catalog.Domain.Categories;

namespace OnlineShop.Modules.Catalog.Application.Categories;

/// <summary>In-memory view of the (small, acyclic) category taxonomy for path and subtree calculations.</summary>
public sealed class CategoryTree
{
    private readonly Dictionary<Guid, CategoryRow> byId;
    private readonly ILookup<Guid?, CategoryRow> byParent;

    public CategoryTree(IReadOnlyList<CategoryRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        byId = rows.ToDictionary(r => r.Id);
        byParent = rows.ToLookup(r => r.ParentCategoryId);
        All = rows;
    }

    public IReadOnlyList<CategoryRow> All { get; }

    public CategoryRow? Find(Guid id) => byId.GetValueOrDefault(id);

    public CategoryRow? FindBySlug(string? slug) =>
        string.IsNullOrWhiteSpace(slug) ? null : All.FirstOrDefault(c => c.Slug == slug.Trim());

    public IEnumerable<CategoryRow> ChildrenOf(Guid? parentId) =>
        byParent[parentId].OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name, StringComparer.Ordinal);

    /// <summary>The category and every descendant.</summary>
    public IReadOnlyCollection<Guid> SelfAndDescendants(Guid id)
    {
        var result = new HashSet<Guid>();
        var pending = new Stack<Guid>();
        pending.Push(id);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (result.Add(current))
            {
                foreach (var child in byParent[current])
                {
                    pending.Push(child.Id);
                }
            }
        }

        return result;
    }

    /// <summary>Root-first path ending at <paramref name="id"/>.</summary>
    public IReadOnlyList<CategoryRow> PathTo(Guid id)
    {
        var path = new List<CategoryRow>();
        var visited = new HashSet<Guid>();
        for (var current = Find(id); current is not null && visited.Add(current.Id); current = current.ParentCategoryId is { } parent ? Find(parent) : null)
        {
            path.Add(current);
        }

        path.Reverse();
        return path;
    }

    /// <summary>Distinct IDs of the given categories plus all their ancestors.</summary>
    public IReadOnlyList<Guid> WithAncestors(IEnumerable<Guid> categoryIds)
    {
        ArgumentNullException.ThrowIfNull(categoryIds);
        var result = new List<Guid>();
        var seen = new HashSet<Guid>();
        foreach (var id in categoryIds)
        {
            foreach (var node in PathTo(id))
            {
                if (seen.Add(node.Id))
                {
                    result.Add(node.Id);
                }
            }

            if (Find(id) is null && seen.Add(id))
            {
                result.Add(id);
            }
        }

        return result;
    }

    /// <summary>A category is shown in navigation when it and all its ancestors are ACTIVE.</summary>
    public bool IsNavigable(Guid id) =>
        PathTo(id) is { Count: > 0 } path && path.All(c => c.Status == CategoryStatusCodes.Active);

    /// <summary>Browsable (by link) when no category on its path is ARCHIVED; HIDDEN only leaves navigation.</summary>
    public bool IsBrowsable(Guid id) =>
        PathTo(id) is { Count: > 0 } path && path.All(c => c.Status != CategoryStatusCodes.Archived);
}
