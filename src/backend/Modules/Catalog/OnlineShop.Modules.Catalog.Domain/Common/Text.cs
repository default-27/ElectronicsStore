using System.Text;
using System.Text.RegularExpressions;

namespace OnlineShop.Modules.Catalog.Domain.Common;

/// <summary>Shared text rules for Catalog values: trimming, required/length checks and slugs.</summary>
public static partial class Text
{
    /// <summary>Trims and requires a non-empty value of at most <paramref name="maxLength"/> characters.</summary>
    public static string Required(string? value, int maxLength, string field, string label)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            throw new DomainException($"{ToSnake(field)}_required", $"{label} is required.", field: field);
        }

        return MaxLength(trimmed, maxLength, field, label);
    }

    /// <summary>Trims; blank becomes null. Enforces the maximum length.</summary>
    public static string? Optional(string? value, int maxLength, string field, string label)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, maxLength, field, label);
    }

    /// <summary>
    /// A URL slug: lower-case ASCII letters, digits and single hyphens. A blank value is derived from
    /// <paramref name="fallback"/> (usually the name).
    /// </summary>
    public static string Slug(string? value, string fallback, int maxLength, string field = "slug")
    {
        var source = string.IsNullOrWhiteSpace(value) ? fallback : value;
        var slug = Slugify(source ?? string.Empty);
        if (slug.Length == 0)
        {
            throw new DomainException("slug_invalid", "Slug must contain at least one letter or digit.", field: field);
        }

        if (slug.Length > maxLength)
        {
            throw new DomainException("slug_too_long", $"Slug must be at most {maxLength} characters.", field: field);
        }

        if (!string.IsNullOrWhiteSpace(value) && !SlugPattern().IsMatch(value.Trim()))
        {
            throw new DomainException(
                "slug_invalid",
                "Slug may contain only lower-case letters, digits and single hyphens.",
                field: field);
        }

        return slug;
    }

    private static string MaxLength(string value, int maxLength, string field, string label)
    {
        if (value.Length > maxLength)
        {
            throw new DomainException($"{ToSnake(field)}_too_long", $"{label} must be at most {maxLength} characters.", field: field);
        }

        return value;
    }

    private static string Slugify(string value)
    {
        var builder = new StringBuilder(value.Length);
        var pendingHyphen = false;
        foreach (var raw in value.Normalize(NormalizationForm.FormD))
        {
            var c = char.ToLowerInvariant(raw);
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (pendingHyphen && builder.Length > 0)
                {
                    builder.Append('-');
                }

                builder.Append(c);
                pendingHyphen = false;
            }
            else if (char.GetUnicodeCategory(raw) != System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                pendingHyphen = true;
            }
        }

        return builder.ToString();
    }

    private static string ToSnake(string field)
    {
        var builder = new StringBuilder(field.Length + 4);
        foreach (var c in field)
        {
            if (char.IsUpper(c))
            {
                builder.Append('_').Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
