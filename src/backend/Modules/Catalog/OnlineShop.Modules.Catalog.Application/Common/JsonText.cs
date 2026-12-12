using System.Text.Json;

namespace OnlineShop.Modules.Catalog.Application.Common;

internal static class JsonText
{
    /// <summary>Parses stored canonical JSON into a detached element for responses.</summary>
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
