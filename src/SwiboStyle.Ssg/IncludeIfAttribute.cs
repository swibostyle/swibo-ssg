namespace SwiboStyle.Ssg;

/// <summary>
/// Says that a page component is part of the site only when the site is built for one of the named targets
/// (<see cref="StaticSiteBuilder.Target"/>): <c>@attribute [IncludeIf("epub")]</c>.
/// </summary>
/// <param name="targets">The names of the targets, compared without regard to case.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class IncludeIfAttribute(params string[] targets) : Attribute
{
    /// <summary>The names of the targets the page is for.</summary>
    public IReadOnlyList<string> Targets { get; } = targets;
}
