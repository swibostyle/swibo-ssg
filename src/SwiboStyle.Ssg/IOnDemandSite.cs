namespace SwiboStyle.Ssg;

/// <summary>
/// The pages of a site that are rendered on request instead of at build time.
/// </summary>
public interface IOnDemandSite
{
    /// <summary>The patterns of every path that <see cref="Resolve"/> may answer. No other path has a page.</summary>
    IReadOnlyList<RoutePattern> Routes { get; }

    /// <summary>Finds the page for a request, or returns <see langword="null"/> when the site has no such page.</summary>
    Page? Resolve(OnDemandRequest request);
}
