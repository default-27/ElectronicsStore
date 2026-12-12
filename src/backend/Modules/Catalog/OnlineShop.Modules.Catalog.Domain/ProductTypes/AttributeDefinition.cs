namespace OnlineShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>JSON value kind of a controlled attribute.</summary>
public enum AttributeKind
{
    /// <summary>JSON integer within the optional range.</summary>
    WholeNumber = 1,

    /// <summary>JSON number (fractional allowed) within the optional range.</summary>
    Number = 2,

    /// <summary>Non-empty JSON string, trimmed, at most <see cref="AttributeDefinition.TextMaxLength"/> characters.</summary>
    Text = 3,

    /// <summary>JSON true/false.</summary>
    YesNo = 4,

    /// <summary>JSON string from <see cref="AttributeDefinition.AllowedValues"/>.</summary>
    Choice = 5,
}

/// <summary>
/// One controlled key of a Product specification or Variant option document. Units are normalized by
/// naming convention: the unit is part of the key (<c>screen_size_in</c>, <c>weight_g</c>, <c>ram_gb</c>),
/// so a value is always stored in that one unit.
/// </summary>
public sealed record AttributeDefinition(
    string Key,
    string Label,
    AttributeKind Kind,
    bool Required = false,
    string? Unit = null,
    decimal? Min = null,
    decimal? Max = null,
    IReadOnlyList<string>? AllowedValues = null,
    bool Filterable = false)
{
    public const int TextMaxLength = 120;

    public static AttributeDefinition WholeNumber(
        string key, string label, decimal min, decimal max, string? unit = null, bool required = false, bool filterable = false) =>
        new(key, label, AttributeKind.WholeNumber, required, unit, min, max, null, filterable);

    public static AttributeDefinition Number(
        string key, string label, decimal min, decimal max, string? unit = null, bool required = false, bool filterable = false) =>
        new(key, label, AttributeKind.Number, required, unit, min, max, null, filterable);

    public static AttributeDefinition TextValue(string key, string label, bool required = false, bool filterable = false) =>
        new(key, label, AttributeKind.Text, required, Filterable: filterable);

    public static AttributeDefinition YesNo(string key, string label, bool required = false, bool filterable = false) =>
        new(key, label, AttributeKind.YesNo, required, Filterable: filterable);

    public static AttributeDefinition Choice(
        string key, string label, IReadOnlyList<string> allowedValues, bool required = false, bool filterable = false) =>
        new(key, label, AttributeKind.Choice, required, AllowedValues: allowedValues, Filterable: filterable);
}
