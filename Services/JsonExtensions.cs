using System.Text.Json;

namespace Widi.Services;

/// <summary>
/// Reads values from JSON that may be missing or of another type.
/// </summary>
internal static class JsonExtensions
{
    /// <summary>
    /// Gets a string property of an object.
    /// </summary>
    /// <param name="element">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string, or an empty string when the property is missing or not a string.</returns>
    public static string GetStringOrEmpty(this JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var value)
            && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? "";
        }

        return "";
    }
}
