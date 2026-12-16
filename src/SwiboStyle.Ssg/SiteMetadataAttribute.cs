namespace SwiboStyle.Ssg;

/// <summary>
/// Attaches a name and a value to a page component. Generated outputs read them from the routes of the site.
/// </summary>
/// <param name="name">The name. It has no meaning to the generator.</param>
/// <param name="value">The value. It has no meaning to the generator.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class SiteMetadataAttribute(string name, string value) : Attribute
{
    /// <summary>The name.</summary>
    public string Name { get; } = name;

    /// <summary>The value.</summary>
    public string Value { get; } = value;
}
