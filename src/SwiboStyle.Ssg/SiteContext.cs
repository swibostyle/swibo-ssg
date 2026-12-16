namespace SwiboStyle.Ssg;

/// <summary>
/// What the function of a generated output receives.
/// </summary>
public sealed class SiteContext
{
    /// <summary>Creates a context.</summary>
    /// <param name="path">The path of the output being generated.</param>
    /// <param name="routes">Every route of the site.</param>
    /// <param name="services">The services of the site.</param>
    public SiteContext(SitePath path, IReadOnlyList<SiteRoute> routes, IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(services);
        Path = path;
        Routes = routes;
        Services = services;
    }

    /// <summary>The path of the output being generated.</summary>
    public SitePath Path { get; }

    /// <summary>Every route of the site, of every kind, in the order they were mapped.</summary>
    public IReadOnlyList<SiteRoute> Routes { get; }

    /// <summary>The services of the site.</summary>
    public IServiceProvider Services { get; }
}
