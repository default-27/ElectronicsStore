using System.Globalization;
using System.Text;
using System.Text.Json;
using OnlineShop.Modules.Catalog.Domain.Common;

namespace OnlineShop.Modules.Catalog.Domain.ProductTypes;

/// <summary>
/// Validates a controlled JSON object against a ProductType attribute list and produces its canonical
/// text: keys sorted ordinally, strings trimmed, numbers normalized. Canonical text makes equal
/// option combinations byte-identical, which the (product_id, option_values) unique index relies on.
/// </summary>
public static class AttributeDocument
{
    public const string Empty = "{}";

    /// <param name="definitions">Allowed keys.</param>
    /// <param name="document">The JSON value; null or undefined means <c>{}</c>.</param>
    /// <param name="field">Request field name used in errors (<c>specifications</c>, <c>optionValues</c>).</param>
    public static string Canonicalize(IReadOnlyList<AttributeDefinition> definitions, JsonElement? document, string field)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var values = new SortedDictionary<string, object>(StringComparer.Ordinal);

        if (document is { ValueKind: not (JsonValueKind.Undefined or JsonValueKind.Null) } element)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(field, $"{field}_not_object", "Must be a JSON object.");
            }

            foreach (var property in element.EnumerateObject())
            {
                var definition = definitions.FirstOrDefault(d => d.Key == property.Name)
                    ?? throw Invalid(field, $"{field}_unknown_key", $"'{property.Name}' is not an allowed key for this product type.");
                if (values.ContainsKey(property.Name))
                {
                    throw Invalid(field, $"{field}_duplicate_key", $"'{property.Name}' appears more than once.");
                }

                values[property.Name] = ReadValue(definition, property.Value, field);
            }
        }

        foreach (var definition in definitions.Where(d => d.Required && !values.ContainsKey(d.Key)))
        {
            throw Invalid(field, $"{field}_missing_key", $"'{definition.Key}' ({definition.Label}) is required.");
        }

        return Write(values);
    }

    /// <summary>Parses and canonicalizes a single filter value given as text (query string).</summary>
    public static object ParseFilterValue(AttributeDefinition definition, string raw, string field)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(raw);
        var trimmed = raw.Trim();
        using var json = definition.Kind switch
        {
            AttributeKind.WholeNumber or AttributeKind.Number or AttributeKind.YesNo => TryParse(trimmed),
            _ => JsonDocument.Parse(JsonSerializer.Serialize(trimmed)),
        } ?? throw Invalid(field, "filter_value_invalid", $"'{raw}' is not a valid value for {definition.Label}.");
        return ReadValue(definition, json.RootElement, field);
    }

    /// <summary>Canonical JSON for a single key/value, used for containment filters.</summary>
    public static string ContainmentFor(string key, object value) =>
        Write(new SortedDictionary<string, object>(StringComparer.Ordinal) { [key] = value });

    private static JsonDocument? TryParse(string text)
    {
        try
        {
            return JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static object ReadValue(AttributeDefinition definition, JsonElement value, string field)
    {
        switch (definition.Kind)
        {
            case AttributeKind.WholeNumber:
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var whole) || whole != decimal.Truncate(whole))
                {
                    throw Invalid(field, $"{field}_type_invalid", $"'{definition.Key}' must be a whole number.");
                }

                CheckRange(definition, whole, field);
                return (long)whole;

            case AttributeKind.Number:
                if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number))
                {
                    throw Invalid(field, $"{field}_type_invalid", $"'{definition.Key}' must be a number.");
                }

                CheckRange(definition, number, field);
                return number / 1.000000000000000000000000000000000m; // strips trailing zeros

            case AttributeKind.YesNo:
                if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw Invalid(field, $"{field}_type_invalid", $"'{definition.Key}' must be true or false.");
                }

                return value.GetBoolean();

            case AttributeKind.Text:
            case AttributeKind.Choice:
                var text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
                if (string.IsNullOrEmpty(text))
                {
                    throw Invalid(field, $"{field}_type_invalid", $"'{definition.Key}' must be a non-empty string.");
                }

                if (text.Length > AttributeDefinition.TextMaxLength)
                {
                    throw Invalid(
                        field, $"{field}_value_too_long", $"'{definition.Key}' must be at most {AttributeDefinition.TextMaxLength} characters.");
                }

                if (definition.Kind == AttributeKind.Choice)
                {
#pragma warning disable CA1308 // Choice values are defined in lower case.
                    text = text.ToLowerInvariant();
#pragma warning restore CA1308
                    if (definition.AllowedValues?.Contains(text) != true)
                    {
                        throw Invalid(
                            field,
                            $"{field}_value_not_allowed",
                            $"'{definition.Key}' must be one of: {string.Join(", ", definition.AllowedValues ?? [])}.");
                    }
                }

                return text;

            default:
                throw new ArgumentOutOfRangeException(nameof(definition));
        }
    }

    private static void CheckRange(AttributeDefinition definition, decimal value, string field)
    {
        if ((definition.Min is { } min && value < min) || (definition.Max is { } max && value > max))
        {
            throw Invalid(
                field,
                $"{field}_out_of_range",
                $"'{definition.Key}' must be between {definition.Min?.ToString(CultureInfo.InvariantCulture)} and "
                + $"{definition.Max?.ToString(CultureInfo.InvariantCulture)}{(definition.Unit is null ? string.Empty : " " + definition.Unit)}.");
        }
    }

    private static string Write(SortedDictionary<string, object> values)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in values)
            {
                switch (value)
                {
                    case long l: writer.WriteNumber(key, l); break;
                    case decimal d: writer.WriteNumber(key, d); break;
                    case bool b: writer.WriteBoolean(key, b); break;
                    case string s: writer.WriteString(key, s); break;
                    default: throw new InvalidOperationException("Unsupported attribute value.");
                }
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static DomainException Invalid(string field, string code, string message) => new(code, message, field: field);
}
