namespace SwiboSsg;

/// <summary>
/// The pages of a site that are rendered on request instead of at build time.
/// </summary>
public interface IOnDemandSite
{
    /// <summary>Finds the page for a request, or returns <see langword="null"/> when the site has no such page.</summary>
    Page? Resolve(OnDemandRequest request);
}
