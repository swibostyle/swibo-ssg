using Microsoft.Extensions.DependencyInjection;

namespace SwiboStyle.Ssg;

/// <summary>
/// Collects the services of a site before the site is built.
/// </summary>
public sealed class StaticSiteBuilder
{
    internal StaticSiteBuilder() => PageRenderer.AddRenderingServices(Services);

    /// <summary>
    /// The services of the site. Page components inject them, and <see cref="IStaticPaths"/> and generated outputs receive them.
    /// </summary>
    public IServiceCollection Services { get; } = new ServiceCollection();

    /// <summary>Builds the site, to which pages, generated outputs and files are then mapped.</summary>
    public StaticSite Build() => new(new PageRenderer(Services));
}
