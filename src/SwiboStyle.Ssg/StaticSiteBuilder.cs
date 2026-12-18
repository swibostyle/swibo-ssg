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

    /// <summary>
    /// The name of what is being built when one project makes more than one thing, such as <c>epub</c> and <c>print</c>
    /// for a book. Pages that say which targets they belong to (<see cref="IncludeIfAttribute"/>, <see cref="ExcludeIfAttribute"/>,
    /// or <c>includeIf</c> and <c>excludeIf</c> in the front matter of a Markdown file) are mapped or left out by it.
    /// <see cref="BuildConfiguration.Of"/> gives the build configuration of the project, which is one way to choose it.
    /// </summary>
    public string? Target { get; set; }

    /// <summary>Builds the site, to which pages, generated outputs and files are then mapped.</summary>
    public StaticSite Build() => new(new PageRenderer(Services)) { Target = Target };
}
