namespace SwiboStyle.Ssg;

/// <summary>
/// One output of a site: the path it is served at, and what it is made from.
/// </summary>
public sealed class SiteRoute
{
    private static readonly IReadOnlyDictionary<string, object?> NoParameters = new Dictionary<string, object?>();
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    /// <summary>Creates a route.</summary>
    /// <param name="path">The path the output is served at.</param>
    /// <param name="kind">What the output is made from.</param>
    /// <param name="component">The root component of a page.</param>
    /// <param name="parameters">The parameters passed to the root component of a page.</param>
    /// <param name="metadata">The names and values attached to the component of a page.</param>
    public SiteRoute(
        SitePath path,
        SiteRouteKind kind,
        Type? component = null,
        IReadOnlyDictionary<string, object?>? parameters = null,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Path = path;
        Kind = kind;
        Component = component;
        Parameters = parameters ?? NoParameters;
        Metadata = metadata ?? NoMetadata;
    }

    /// <summary>The path the output is served at.</summary>
    public SitePath Path { get; }

    /// <summary>What the output is made from.</summary>
    public SiteRouteKind Kind { get; }

    /// <summary>The root component of a page, or <see langword="null"/> for any other kind of route.</summary>
    public Type? Component { get; }

    /// <summary>The parameters passed to the root component of a page. Empty for any other kind of route.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get; }

    /// <summary>
    /// The names and values that <see cref="SiteMetadataAttribute"/> attaches to the component of a page.
    /// Empty for any other kind of route.
    /// </summary>
    public IReadOnlyDictionary<string, string> Metadata { get; }

    /// <summary>Creates the route of a page, reading the metadata from its component.</summary>
    /// <exception cref="InvalidOperationException">The component has two <see cref="SiteMetadataAttribute"/> with the same name.</exception>
    internal static SiteRoute ForPage(Page page)
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var attribute in page.Component.GetCustomAttributes(typeof(SiteMetadataAttribute), inherit: false).Cast<SiteMetadataAttribute>())
        {
            if (!metadata.TryAdd(attribute.Name, attribute.Value))
            {
                throw new InvalidOperationException($"{page.Component} has more than one SiteMetadata named '{attribute.Name}'.");
            }
        }

        return new SiteRoute(page.Path, SiteRouteKind.Page, page.Component, page.Parameters, metadata);
    }
}
