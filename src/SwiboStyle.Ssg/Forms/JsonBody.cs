using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// The body of a request that was sent as JSON. The host has checked that it is well-formed JSON and not too large.
/// </summary>
/// <remarks>
/// A handler that takes a parameter of this type accepts JSON instead of a form.
/// The body is never read into a type through reflection: name the type information generated at build time, or walk the document.
/// </remarks>
public sealed class JsonBody
{
    /// <summary>Wraps JSON text.</summary>
    public JsonBody(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
    }

    /// <summary>The JSON text as it was sent.</summary>
    public string Text { get; }

    /// <summary>Parses the body. Dispose the document when done.</summary>
    public JsonDocument Parse() => JsonDocument.Parse(Text);

    /// <summary>
    /// Reads the body into a value, using type information generated at build time.
    /// Returns <see langword="null"/> when the JSON does not have the shape of the type.
    /// </summary>
    public TValue? Read<TValue>(JsonTypeInfo<TValue> jsonTypeInfo)
        where TValue : class
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        try
        {
            return JsonSerializer.Deserialize(Text, jsonTypeInfo);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
