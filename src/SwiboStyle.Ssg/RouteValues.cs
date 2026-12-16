namespace SwiboStyle.Ssg;

/// <summary>
/// The values for the parameters of one route, by parameter name. Names are compared without regard to case.
/// </summary>
public sealed class RouteValues : Dictionary<string, object?>
{
    /// <summary>Creates an empty set of values.</summary>
    public RouteValues()
        : base(StringComparer.OrdinalIgnoreCase)
    {
    }
}
