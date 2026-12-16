namespace SwiboStyle.Ssg;

/// <summary>
/// What a route of a site is made from.
/// </summary>
public enum SiteRouteKind
{
    /// <summary>A page rendered by a component.</summary>
    Page,

    /// <summary>An output made by a function mapped to the path.</summary>
    Generated,

    /// <summary>A file copied from a directory.</summary>
    File,
}
