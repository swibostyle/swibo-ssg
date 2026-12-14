using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace SwiboSsg;

/// <summary>
/// One page of a site: the path it is served at, and the root component and parameters that render it.
/// </summary>
/// <remarks>
/// A path that ends with <c>/</c> is a directory-style page. Any other path names a file, such as <c>/404.html</c>.
/// </remarks>
public sealed class Page
{
    private Page(
        SitePath path,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type component,
        IReadOnlyDictionary<string, object?> parameters)
    {
        Path = path;
        Component = component;
        Parameters = parameters;
    }

    /// <summary>The path the page is served at.</summary>
    public SitePath Path { get; }

    /// <summary>The root component type.</summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type Component { get; }

    /// <summary>The parameters passed to the root component.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get; }

    /// <summary>Creates a page rendered by <typeparamref name="TComponent"/>.</summary>
    public static Page Create<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        string path,
        IReadOnlyDictionary<string, object?>? parameters = null)
        where TComponent : IComponent
        => new(SitePath.Parse(path), typeof(TComponent), parameters ?? new Dictionary<string, object?>());
}
