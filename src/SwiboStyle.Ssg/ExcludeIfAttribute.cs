namespace SwiboStyle.Ssg;

/// <summary>
/// Says that a page component is left out of the site when the site is built for one of the named targets
/// (<see cref="StaticSiteBuilder.Target"/>): <c>@attribute [ExcludeIf("print")]</c>.
/// </summary>
/// <param name="targets">The names of the targets, compared without regard to case.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ExcludeIfAttribute(params string[] targets) : Attribute
{
    /// <summary>The names of the targets the page is not for.</summary>
    public IReadOnlyList<string> Targets { get; } = targets;
}
