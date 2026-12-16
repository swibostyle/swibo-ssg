namespace SwiboStyle.Ssg;

/// <summary>
/// Implemented by a page component whose route has parameters, to list the values that are generated as static pages.
/// </summary>
public interface IStaticPaths
{
    /// <summary>The values of the route parameters, one set for each page. They are also passed to the component as parameters.</summary>
    /// <param name="services">The services of the site.</param>
    static abstract IEnumerable<RouteValues> GetStaticPaths(IServiceProvider services);
}
