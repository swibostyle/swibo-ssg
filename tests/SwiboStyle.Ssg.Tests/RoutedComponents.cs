using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace SwiboStyle.Ssg.Tests;

/// <summary>A component with the attributes that two <c>@page</c> directives compile to.</summary>
[Route("/articles/{slug}")]
[Route("/archive/{year}/{slug}/")]
public sealed class RoutedArticle : ComponentBase
{
    [Parameter]
    public string Slug { get; set; } = "";

    [Parameter]
    public string? Year { get; set; }

    [Parameter]
    public string? Note { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
        => builder.AddContent(0, $"{Year}|{Slug}|{Note}");
}

[Route("/items/{id:int}")]
public sealed class ConstrainedRoute : ComponentBase;

[Route("/about")]
public sealed class RoutedAbout : ComponentBase;

[Route("/feed.xml")]
public sealed class RoutedFile : ComponentBase;

[Route("/notes/{slug}")]
public sealed class RoutedNote : ComponentBase
{
    [Parameter]
    public string Slug { get; set; } = "";

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Slug);
}

[Route("/{language}/feed.xml")]
public sealed class RoutedLanguageFile : ComponentBase
{
    [Parameter]
    public string Language { get; set; } = "";
}
