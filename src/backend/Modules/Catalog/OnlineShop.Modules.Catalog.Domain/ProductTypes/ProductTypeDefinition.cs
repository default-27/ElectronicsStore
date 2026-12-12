namespace OnlineShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>
/// A technical product classification maintained in code (there is no product_types table). It defines
/// the shared <see cref="Specifications"/> keys of a Product and the SKU-specific <see cref="Options"/>
/// keys of its Variants.
/// </summary>
public sealed record ProductTypeDefinition(
    string Code,
    string DisplayName,
    IReadOnlyList<AttributeDefinition> Specifications,
    IReadOnlyList<AttributeDefinition> Options)
{
    public AttributeDefinition? FindSpecification(string key) => Specifications.FirstOrDefault(a => a.Key == key);

    public AttributeDefinition? FindOption(string key) => Options.FirstOrDefault(a => a.Key == key);
}
