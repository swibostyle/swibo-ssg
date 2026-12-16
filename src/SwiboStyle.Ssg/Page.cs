using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace SwiboStyle.Ssg;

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

    /// <summary>
    /// Creates a page rendered by <typeparamref name="TComponent"/>, at the path its <c>@page</c> directive declares.
    /// Route parameters take their values from <paramref name="parameters"/>, which are also passed to the component.
    /// </summary>
    /// <remarks>
    /// A route whose last segment has a file extension, such as <c>/404.html</c>, names a file.
    /// Any other route is served in its directory form, with or without a trailing slash in the directive.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The component does not have exactly one <c>@page</c> directive, its route is invalid, or a route parameter has no value.
    /// </exception>
    public static Page FromRoute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        IReadOnlyDictionary<string, object?>? parameters = null)
        where TComponent : IComponent
    {
        var templates = RoutePattern.DeclaredBy(typeof(TComponent));
        if (templates.Count != 1)
        {
            throw new ArgumentException($"{typeof(TComponent)} has more than one @page directive; create its pages by path.", nameof(TComponent));
        }

        return FromTemplate(typeof(TComponent), templates[0], parameters ?? new Dictionary<string, object?>());
    }

    /// <summary>Creates a page at the path that one route template of a component makes with the given parameters.</summary>
    internal static Page FromTemplate(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type component,
        string template,
        IReadOnlyDictionary<string, object?> parameters)
    {
        var fileName = template[(template.LastIndexOf('/') + 1)..];
        var path = NamesFile(fileName)
            ? RoutePattern.Parse(template[..^fileName.Length]).Format(parameters) + fileName
            : RoutePattern.Parse(RoutePattern.DirectoryForm(template)).Format(parameters);
        return new(SitePath.Parse(path), component, parameters);
    }

    /// <summary>Whether the last segment of a route template is a file name: literal text with an extension.</summary>
    internal static bool NamesFile(string lastSegment)
        => !lastSegment.Contains('{') && System.IO.Path.HasExtension(lastSegment);
}
