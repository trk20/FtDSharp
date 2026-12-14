using System.Text.Json;

namespace FtDSharp.CodeGen.Scanning;

/// <summary>Reads a game <c>.item</c> file: class, English name, description, and how it's reached by the build menu.</summary>
internal static class ItemReader
{
    public static ScannedItem? Read(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
        var root = document.RootElement;
        if (!root.TryGetProperty("Code", out var code) || !code.TryGetProperty("ClassName", out var className)) return null;
        var name = className.GetString();
        if (string.IsNullOrEmpty(name) || Reference(root, "ComponentId") is not { } guid) return null;
        bool shown = root.TryGetProperty("DisplayOnInventory", out var display) && display.ValueKind == JsonValueKind.True;
        var activeBlock = root.TryGetProperty("ActiveBlockLink", out var link) && link.TryGetProperty("IsValidReference", out var valid) && valid.ValueKind == JsonValueKind.True
            ? Reference(link, "Reference")
            : null;
        var variantOf = root.TryGetProperty("InventoryTabOrVariantId", out var tab) ? Reference(tab, "Reference") : null;
        return new ScannedItem(guid, name, English(root, "DisplayName"), English(root, "Description"), shown, activeBlock, variantOf);
    }

    private static string? Reference(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out var reference) && reference.TryGetProperty("Guid", out var guid) ? guid.GetString() : null;

    /// <summary>Localised texts are written as <c>###key#?!English text</c>.</summary>
    private static string English(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || value.GetString() is not { } text) return "";
        int marker = text.IndexOf("#?!", StringComparison.Ordinal);
        return (marker < 0 ? text : text[(marker + 3)..]).Trim();
    }
}
