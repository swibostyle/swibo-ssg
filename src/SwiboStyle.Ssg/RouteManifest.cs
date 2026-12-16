using System.Text.Json;

namespace SwiboStyle.Ssg;

/// <summary>
/// The list of on-demand routes in the form a host reads, so that it can tell which paths are worth rendering.
/// </summary>
public static class RouteManifest
{
    /// <summary>
    /// Writes the routes as UTF-8 JSON: <c>{"onDemand":["/news/*/"]}</c>, in wildcard form and ordinal order.
    /// </summary>
    public static byte[] ToJson(IEnumerable<RoutePattern> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("onDemand");
            foreach (var wildcard in routes.Select(route => route.ToWildcard()).Order(StringComparer.Ordinal))
            {
                writer.WriteStringValue(wildcard);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }
}
