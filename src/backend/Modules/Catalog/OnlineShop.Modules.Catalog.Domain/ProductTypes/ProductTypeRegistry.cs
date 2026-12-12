using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>
/// The code-managed ProductType set and its JSON rules (Phase 02 initial set). Add a type or key here;
/// removing a key or tightening a range requires a data review because stored documents must stay valid.
/// </summary>
public static class ProductTypeRegistry
{
    public const int CodeMaxLength = 50;

    private static readonly string[] OperatingSystems = ["windows", "macos", "linux", "chromeos", "none"];
    private static readonly string[] MobileOperatingSystems = ["android", "ios", "ipados", "other"];
    private static readonly string[] PanelTypes = ["ips", "va", "tn", "oled", "qled", "mini_led", "led"];
    private static readonly string[] TvResolutions = ["hd", "fhd", "4k", "8k"];
    private static readonly string[] HeadphoneFormFactors = ["over_ear", "on_ear", "in_ear"];
    private static readonly string[] AccessoryTypes =
        ["mouse", "keyboard", "charger", "cable", "case", "speaker", "webcam", "storage", "controller", "other"];

    private static readonly AttributeDefinition ColorOption = AttributeDefinition.TextValue("color", "Color", filterable: true);
    private static readonly AttributeDefinition RamOption =
        AttributeDefinition.WholeNumber("ram_gb", "Memory", 1, 512, "GB", filterable: true);
    private static readonly AttributeDefinition StorageOption =
        AttributeDefinition.WholeNumber("storage_gb", "Storage", 1, 16384, "GB", filterable: true);

    public static readonly ProductTypeDefinition Laptop = new(
        "LAPTOP",
        "Laptop",
        [
            AttributeDefinition.TextValue("cpu", "Processor", required: true),
            AttributeDefinition.Number("screen_size_in", "Screen size", 10, 20, "in", required: true, filterable: true),
            AttributeDefinition.TextValue("gpu", "Graphics"),
            AttributeDefinition.TextValue("resolution", "Resolution"),
            AttributeDefinition.WholeNumber("weight_g", "Weight", 300, 6000, "g"),
            AttributeDefinition.Number("battery_wh", "Battery", 10, 120, "Wh"),
            AttributeDefinition.Choice("os", "Operating system", OperatingSystems, filterable: true),
        ],
        [RamOption, StorageOption, ColorOption]);

    public static readonly ProductTypeDefinition Smartphone = new(
        "SMARTPHONE",
        "Smartphone",
        [
            AttributeDefinition.Number("screen_size_in", "Screen size", 4, 8, "in", required: true, filterable: true),
            AttributeDefinition.WholeNumber("battery_mah", "Battery", 1000, 10000, "mAh"),
            AttributeDefinition.Choice("os", "Operating system", MobileOperatingSystems, filterable: true),
            AttributeDefinition.WholeNumber("camera_mp", "Main camera", 1, 300, "MP"),
            AttributeDefinition.YesNo("has_5g", "5G", filterable: true),
        ],
        [StorageOption, RamOption, ColorOption]);

    public static readonly ProductTypeDefinition Tablet = new(
        "TABLET",
        "Tablet",
        [
            AttributeDefinition.Number("screen_size_in", "Screen size", 7, 15, "in", required: true, filterable: true),
            AttributeDefinition.WholeNumber("battery_mah", "Battery", 1000, 20000, "mAh"),
            AttributeDefinition.Choice("os", "Operating system", MobileOperatingSystems, filterable: true),
            AttributeDefinition.YesNo("cellular", "Cellular", filterable: true),
        ],
        [StorageOption, ColorOption]);

    public static readonly ProductTypeDefinition Headphones = new(
        "HEADPHONES",
        "Headphones",
        [
            AttributeDefinition.Choice("form_factor", "Form factor", HeadphoneFormFactors, required: true, filterable: true),
            AttributeDefinition.YesNo("wireless", "Wireless", required: true, filterable: true),
            AttributeDefinition.YesNo("noise_cancelling", "Noise cancelling", filterable: true),
            AttributeDefinition.WholeNumber("battery_hours", "Battery life", 1, 200, "h"),
        ],
        [ColorOption]);

    public static readonly ProductTypeDefinition Monitor = new(
        "MONITOR",
        "Monitor",
        [
            AttributeDefinition.Number("screen_size_in", "Screen size", 17, 57, "in", required: true, filterable: true),
            AttributeDefinition.TextValue("resolution", "Resolution", required: true, filterable: true),
            AttributeDefinition.WholeNumber("refresh_rate_hz", "Refresh rate", 50, 540, "Hz", filterable: true),
            AttributeDefinition.Choice("panel_type", "Panel", PanelTypes, filterable: true),
        ],
        []);

    public static readonly ProductTypeDefinition Tv = new(
        "TV",
        "TV",
        [
            AttributeDefinition.Number("screen_size_in", "Screen size", 24, 100, "in", required: true, filterable: true),
            AttributeDefinition.Choice("resolution", "Resolution", TvResolutions, required: true, filterable: true),
            AttributeDefinition.Choice("panel_type", "Panel", PanelTypes, filterable: true),
            AttributeDefinition.WholeNumber("refresh_rate_hz", "Refresh rate", 50, 240, "Hz", filterable: true),
        ],
        []);

    public static readonly ProductTypeDefinition Accessory = new(
        "ACCESSORY",
        "Accessory",
        [
            AttributeDefinition.Choice("accessory_type", "Accessory type", AccessoryTypes, required: true, filterable: true),
            AttributeDefinition.YesNo("wireless", "Wireless", filterable: true),
            AttributeDefinition.TextValue("connector", "Connector"),
        ],
        [ColorOption]);

    public static readonly ProductTypeDefinition Generic = new("GENERIC", "Other electronics", [], [ColorOption]);

    public static IReadOnlyList<ProductTypeDefinition> All { get; } =
        [Laptop, Smartphone, Tablet, Headphones, Monitor, Tv, Accessory, Generic];

    public static ProductTypeDefinition? Find(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        return All.FirstOrDefault(t => t.Code == normalized);
    }

    public static ProductTypeDefinition Get(string? code) =>
        Find(code) ?? throw new DomainException(
            "product_type_unknown",
            $"Unknown product type. Use one of: {string.Join(", ", All.Select(t => t.Code))}.",
            field: "productTypeCode");
}
