using System.Text.Json;

namespace SwiboStyle.Ssg.Cloudflare;

/// <summary>
/// Keeps the two lists of routes that reach the Worker in step: the one the Worker script reads, which the build writes,
/// and the one the platform reads, which is written by hand in the Wrangler configuration.
/// </summary>
/// <remarks>
/// The Worker script answers only the routes in its list. The platform sends to the Worker only the requests that match
/// <c>assets.run_worker_first</c>, and serves every other request from the static files alone.
/// When only one of the two is changed, a page or a form silently stops being reachable.
/// </remarks>
public static class CloudflareWorkerRoutes
{
    private static readonly JsonDocumentOptions Jsonc = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>
    /// The patterns that tell the platform which requests must reach the Worker before static files are tried, in ordinal order.
    /// A route without parameters is listed with and without its trailing slash, except the root, which has no other form.
    /// A route with parameters becomes a prefix: everything below its first parameter reaches the Worker.
    /// A pattern that a prefix already covers is left out, because the platform refuses a list with a redundant pattern.
    /// </summary>
    public static IReadOnlyList<string> WorkerFirstPatterns(IEnumerable<RoutePattern> routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var patterns = routes
            .Select(route => route.ToWildcard())
            .SelectMany(PatternsOf)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var prefixes = patterns.Where(pattern => pattern.EndsWith('*')).Select(pattern => pattern[..^1]).ToList();
        return patterns
            .Where(pattern => !prefixes.Any(prefix => pattern.StartsWith(prefix, StringComparison.Ordinal) && pattern != prefix + "*"))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Writes the list the Worker script reads to <paramref name="routesFile"/>, and checks that
    /// <c>assets.run_worker_first</c> in <paramref name="wranglerFile"/> sends exactly those routes to the Worker.
    /// </summary>
    /// <param name="routesFile">The file the Worker script imports. It is not part of the site's output.</param>
    /// <param name="wranglerFile">The Wrangler configuration, as JSON with comments.</param>
    /// <param name="onDemandRoutes">The routes of pages rendered on demand.</param>
    /// <param name="formRoutes">The routes of forms and JSON endpoints.</param>
    /// <exception cref="InvalidOperationException">The configuration does not send the same routes to the Worker.</exception>
    public static void Write(string routesFile, string wranglerFile, IEnumerable<RoutePattern> onDemandRoutes, IEnumerable<RoutePattern>? formRoutes = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(routesFile);
        ArgumentException.ThrowIfNullOrEmpty(wranglerFile);
        ArgumentNullException.ThrowIfNull(onDemandRoutes);
        var pages = onDemandRoutes.ToList();
        var forms = (formRoutes ?? []).ToList();

        if (Path.GetDirectoryName(Path.GetFullPath(routesFile)) is { } directory)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(routesFile, RouteManifest.ToJson(pages, forms));
        Check(File.ReadAllText(wranglerFile), wranglerFile, pages.Concat(forms));
    }

    /// <summary>Checks that <c>assets.run_worker_first</c> in a Wrangler configuration sends exactly <paramref name="routes"/> to the Worker.</summary>
    /// <param name="wranglerJson">The content of the configuration, as JSON with comments.</param>
    /// <param name="name">How to name the configuration in the error.</param>
    /// <param name="routes">Every route the Worker answers.</param>
    /// <exception cref="InvalidOperationException">The configuration does not send the same routes to the Worker.</exception>
    public static void Check(string wranglerJson, string name, IEnumerable<RoutePattern> routes)
    {
        ArgumentNullException.ThrowIfNull(wranglerJson);
        var expected = WorkerFirstPatterns(routes);
        using var wrangler = JsonDocument.Parse(wranglerJson, Jsonc);
        var configured = wrangler.RootElement.TryGetProperty("assets", out var assets)
            && assets.ValueKind == JsonValueKind.Object
            && assets.TryGetProperty("run_worker_first", out var patterns)
            && patterns.ValueKind == JsonValueKind.Array
                ? patterns.EnumerateArray().Select(pattern => pattern.ValueKind == JsonValueKind.String ? pattern.GetString()! : pattern.GetRawText()).Order(StringComparer.Ordinal).ToList()
                : [];

        if (!expected.SequenceEqual(configured, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"assets.run_worker_first in {name} must be [{Quote(expected)}], but is [{Quote(configured)}]. " +
                "It is written by hand and must list the routes the site declares.");
        }
    }

    private static IEnumerable<string> PatternsOf(string wildcardRoute)
    {
        var parameter = wildcardRoute.IndexOf('*', StringComparison.Ordinal);
        if (parameter >= 0)
        {
            return [wildcardRoute[..(parameter + 1)]];
        }

        return wildcardRoute == "/" ? [wildcardRoute] : [wildcardRoute[..^1], wildcardRoute];
    }

    private static string Quote(IEnumerable<string> patterns) => string.Join(", ", patterns.Select(pattern => $"\"{pattern}\""));
}
