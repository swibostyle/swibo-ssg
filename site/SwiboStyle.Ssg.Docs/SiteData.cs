using System.Text.Json;
using System.Text.Json.Serialization;

namespace SwiboStyle.Ssg.Docs;

/// <summary>
/// What pages rendered on request need to know about the rest of the site.
/// Written at build time and handed to the on-demand host, which has no access to the content files.
/// </summary>
/// <param name="Navigation">The document list shown on every page.</param>
public sealed record SiteData(IReadOnlyList<NavigationEntry> Navigation)
{
    /// <summary>Serializes the data as UTF-8 JSON.</summary>
    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, SiteDataJsonContext.Default.SiteData);

    /// <summary>Reads the data from UTF-8 JSON.</summary>
    /// <exception cref="JsonException">The JSON is not valid site data.</exception>
    public static SiteData FromJson(ReadOnlySpan<byte> json)
        => JsonSerializer.Deserialize(json, SiteDataJsonContext.Default.SiteData)
            ?? throw new JsonException("The site data is null.");
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SiteData))]
internal sealed partial class SiteDataJsonContext : JsonSerializerContext;
