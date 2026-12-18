using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SwiboStyle.Ssg;

/// <summary>
/// The site data file: one JSON object with a member for each kind of build data, named after its type.
/// </summary>
internal sealed class SiteDataFile
{
    private readonly Dictionary<string, byte[]> _members = new(StringComparer.Ordinal);

    public bool IsEmpty => _members.Count == 0;

    public static SiteDataFile Parse(ReadOnlySpan<byte> json)
    {
        var file = new SiteDataFile();
        if (json.IsEmpty)
        {
            return file;
        }

        using var parsed = JsonDocument.Parse(json.ToArray());
        foreach (var member in parsed.RootElement.EnumerateObject())
        {
            file._members[member.Name] = JsonSerializer.SerializeToUtf8Bytes(member.Value, SiteDataJson.Default.JsonElement);
        }

        return file;
    }

    public void Set<T>(T value, JsonTypeInfo<T> type)
        => _members[NameOf<T>()] = JsonSerializer.SerializeToUtf8Bytes(value, type);

    public T Get<T>(JsonTypeInfo<T> type)
        => _members.TryGetValue(NameOf<T>(), out var json) && JsonSerializer.Deserialize(json, type) is { } value
            ? value
            : throw new InvalidOperationException($"The site data has no {NameOf<T>()}. Build the site again, so that the data and the module agree.");

    public byte[] ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (name, json) in _members.OrderBy(member => member.Key, StringComparer.Ordinal))
            {
                writer.WritePropertyName(name);
                writer.WriteRawValue(json);
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static string NameOf<T>() => typeof(T).FullName ?? typeof(T).Name;
}

[System.Text.Json.Serialization.JsonSerializable(typeof(JsonElement))]
internal sealed partial class SiteDataJson : System.Text.Json.Serialization.JsonSerializerContext;
