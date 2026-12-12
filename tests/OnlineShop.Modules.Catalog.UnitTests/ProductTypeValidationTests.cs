using System.Text.Json;
using OnlineShop.Modules.Catalog.Domain.Common;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.UnitTests;

// FR-CAT-009: ProductType-specific attributes are validated in Catalog code (no EAV, no product_types table).
public sealed class ProductTypeValidationTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Specs(ProductTypeDefinition type, string json) =>
        AttributeDocument.Canonicalize(type.Specifications, Json(json), "specifications");

    private static string Options(ProductTypeDefinition type, string json) =>
        AttributeDocument.Canonicalize(type.Options, Json(json), "optionValues");

    private static DomainException Rejects(Func<string> act) => Assert.Throws<DomainException>(() => act());

    [Fact]
    public void Valid_specifications_are_canonicalized_with_sorted_keys_and_trimmed_text()
    {
        var canonical = Specs(ProductTypeRegistry.Laptop, """{"screen_size_in": 14.0, "cpu": "  8-core  ", "os": "WINDOWS"}""");

        Assert.Equal("""{"cpu":"8-core","os":"windows","screen_size_in":14}""", canonical);
    }

    [Fact]
    public void Equivalent_option_documents_have_identical_canonical_text()
    {
        var first = Options(ProductTypeRegistry.Laptop, """{"storage_gb": 512, "ram_gb": 16.0}""");
        var second = Options(ProductTypeRegistry.Laptop, """{"ram_gb": 16, "storage_gb": 512}""");

        Assert.Equal(first, second);
    }

    [Fact]
    public void Missing_or_null_documents_become_an_empty_object_when_nothing_is_required()
    {
        Assert.Equal("{}", AttributeDocument.Canonicalize(ProductTypeRegistry.Laptop.Options, null, "optionValues"));
        Assert.Equal("{}", Options(ProductTypeRegistry.Laptop, "null"));
    }

    [Fact]
    public void Unknown_keys_are_rejected()
    {
        var error = Rejects(() => Specs(ProductTypeRegistry.Laptop, """{"cpu":"x","screen_size_in":14,"color":"red"}"""));

        Assert.Equal("specifications_unknown_key", error.Code);
        Assert.Equal("specifications", error.Field);
    }

    [Fact]
    public void Required_keys_must_be_present()
    {
        Assert.Equal("specifications_missing_key", Rejects(() => Specs(ProductTypeRegistry.Laptop, """{"cpu":"x"}""")).Code);
    }

    [Theory]
    [InlineData("""{"cpu":"x","screen_size_in":"14"}""")] // number given as string
    [InlineData("""{"cpu":5,"screen_size_in":14}""")] // text given as number
    [InlineData("""{"cpu":"x","screen_size_in":14,"weight_g":1300.5}""")] // whole number with a fraction
    [InlineData("""{"cpu":"   ","screen_size_in":14}""")] // blank text
    public void Values_of_the_wrong_type_are_rejected(string json)
    {
        Assert.Equal("specifications_type_invalid", Rejects(() => Specs(ProductTypeRegistry.Laptop, json)).Code);
    }

    [Theory]
    [InlineData(9.9)]
    [InlineData(20.1)]
    public void Values_outside_the_normalized_range_are_rejected(double screen)
    {
        var json = $$"""{"cpu":"x","screen_size_in":{{screen.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}""";

        Assert.Equal("specifications_out_of_range", Rejects(() => Specs(ProductTypeRegistry.Laptop, json)).Code);
    }

    [Fact]
    public void Range_bounds_are_inclusive()
    {
        Assert.Contains("\"screen_size_in\":10", Specs(ProductTypeRegistry.Laptop, """{"cpu":"x","screen_size_in":10}"""), StringComparison.Ordinal);
        Assert.Contains("\"screen_size_in\":20", Specs(ProductTypeRegistry.Laptop, """{"cpu":"x","screen_size_in":20}"""), StringComparison.Ordinal);
    }

    [Fact]
    public void Choice_values_must_come_from_the_allowed_list()
    {
        Assert.Equal(
            "specifications_value_not_allowed",
            Rejects(() => Specs(ProductTypeRegistry.Laptop, """{"cpu":"x","screen_size_in":14,"os":"beos"}""")).Code);
    }

    [Fact]
    public void Documents_must_be_json_objects()
    {
        Assert.Equal("optionValues_not_object", Rejects(() => Options(ProductTypeRegistry.Laptop, "[1,2]")).Code);
    }

    [Fact]
    public void Generic_products_accept_only_an_empty_specification_object()
    {
        Assert.Equal("{}", Specs(ProductTypeRegistry.Generic, "{}"));
        Assert.Equal("specifications_unknown_key", Rejects(() => Specs(ProductTypeRegistry.Generic, """{"anything":1}""")).Code);
    }

    [Fact]
    public void Monitors_and_tvs_have_no_variant_options()
    {
        Assert.Equal("{}", Options(ProductTypeRegistry.Monitor, "{}"));
        Assert.Equal("optionValues_unknown_key", Rejects(() => Options(ProductTypeRegistry.Tv, """{"color":"black"}""")).Code);
    }

    [Fact]
    public void Product_type_codes_are_looked_up_case_insensitively_and_unknown_codes_are_rejected()
    {
        Assert.Same(ProductTypeRegistry.Smartphone, ProductTypeRegistry.Get(" smartphone "));
        Assert.Equal("product_type_unknown", Assert.Throws<DomainException>(() => ProductTypeRegistry.Get("TOASTER")).Code);
    }

    [Fact]
    public void Every_registered_type_has_unique_codes_and_keys()
    {
        Assert.Equal(ProductTypeRegistry.All.Count, ProductTypeRegistry.All.Select(t => t.Code).Distinct().Count());
        foreach (var type in ProductTypeRegistry.All)
        {
            Assert.Equal(type.Specifications.Count, type.Specifications.Select(a => a.Key).Distinct().Count());
            Assert.Equal(type.Options.Count, type.Options.Select(a => a.Key).Distinct().Count());
            Assert.All(type.Specifications.Concat(type.Options), a => Assert.Matches("^[a-z0-9_]+$", a.Key));
        }
    }

    [Fact] // FR-CAT-010: filter values are parsed with the attribute's type
    public void Filter_values_are_parsed_by_attribute_kind()
    {
        Assert.Equal(16L, AttributeDocument.ParseFilterValue(ProductTypeRegistry.Laptop.FindOption("ram_gb")!, "16", "opt.ram_gb"));
        Assert.Equal(true, AttributeDocument.ParseFilterValue(ProductTypeRegistry.Smartphone.FindSpecification("has_5g")!, "true", "spec.has_5g"));
        Assert.Equal("Black", AttributeDocument.ParseFilterValue(ProductTypeRegistry.Laptop.FindOption("color")!, " Black ", "opt.color"));
        Assert.Equal(
            "filter_value_invalid",
            Assert.Throws<DomainException>(() => AttributeDocument.ParseFilterValue(ProductTypeRegistry.Laptop.FindOption("ram_gb")!, "lots", "opt.ram_gb")).Code);
    }
}
