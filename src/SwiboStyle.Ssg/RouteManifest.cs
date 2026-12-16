using System.Text.Json;

namespace SwiboStyle.Ssg;

/// <summary>
/// The lists of on-demand routes and form routes in the form a host reads,
/// so that it can tell which requests are worth handing to the rendering module.
/// </summary>
public static class RouteManifest
{
    /// <summary>
    /// Writes the routes as UTF-8 JSON: <c>{"onDemand":["/news/*/"],"forms":["/contact/"]}</c>, in wildcard form and ordinal order.
    /// </summary>
    /// <param name="routes">The routes of the pages rendered on request.</param>
    /// <param name="formRoutes">The routes that accept a form submission.</param>
    public static byte[] ToJson(IEnumerable<RoutePattern> routes, IEnumerable<RoutePattern>? formRoutes = null)
    {
        ArgumentNullException.ThrowIfNull(routes);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            WriteRoutes(writer, "onDemand", routes);
            WriteRoutes(writer, "forms", formRoutes ?? []);
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteRoutes(Utf8JsonWriter writer, string name, IEnumerable<RoutePattern> routes)
    {
        writer.WriteStartArray(name);
        foreach (var wildcard in routes.Select(route => route.ToWildcard()).Order(StringComparer.Ordinal))
        {
            writer.WriteStringValue(wildcard);
        }

        writer.WriteEndArray();
    }
}
