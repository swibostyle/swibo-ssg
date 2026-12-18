using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class MarkdownComponentTests
{
    [Fact]
    public async Task MapsMarkdownComponentsNextToMarkdownFilesWithTheSameLayout()
    {
        const string directory = "MarkdownComponents";
        var output = Directory.CreateTempSubdirectory("swibo-md-component-").FullName;
        Directory.CreateDirectory(Path.Combine(directory, "notes"));
        File.WriteAllText(Path.Combine(directory, "notes", "plain.md"), "---\ntitle: Plain\n---\n\nA plain file.\n");
        try
        {
            await using var site = StaticSite.CreateBuilder().Build();

            var documents = site.MapMarkdownPages<MarkdownLayout>(directory, new MarkdownOptions { Ruby = true }, typeof(SideNote_md).Assembly);
            var written = await site.GenerateAsync(output);

            Assert.Equal(["notes/SideNote.md.razor", "notes/plain.md"], documents.Select(document => document.SourceFile));
            Assert.Equal(["/notes/side-note/", "/notes/plain/"], documents.Select(document => document.Path.Value));
            Assert.Equal("A side note", documents[0].Title);
            Assert.Equal(3, documents[0].Metadata.GetInteger("order"));
            Assert.Equal(["notes/plain/index.html", "notes/side-note/index.html"], written.Order(StringComparer.Ordinal));
            Assert.Equal(
                "<!DOCTYPE html>\n<title>A side note</title><body class=\"aside\">"
                + "<h1 id=\"side\">Side</h1>\n<p>Read as <strong>Markdown</strong>, with <ruby>山<rp>（</rp><rt>やま</rt><rp>）</rp></ruby> and the value 7.</p>\n"
                + "<aside><p>Inside <em>too</em>.</p>\n</aside>\n</body>",
                File.ReadAllText(Path.Combine(output, "notes", "side-note", "index.html")));
        }
        finally
        {
            Directory.Delete(output, recursive: true);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void StopsOnFrontMatterItDoesNotUnderstand()
        => Assert.Throws<FormatException>(() => MarkdownMetadata.Split("notes/Broken.md.razor", "---\ntitle\n---\n"));

    /// <summary>Wraps what is inside it, as a component of a project would.</summary>
    public sealed class Aside : ComponentBase
    {
        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "aside");
            builder.AddContent(1, ChildContent);
            builder.CloseElement();
        }
    }
}

/// <summary>
/// Written as Razor and the build write a file called <c>MarkdownComponents/notes/SideNote.md.razor</c>:
/// the first half is what Razor makes of the file, the second half is the part the build adds.
/// </summary>
[MarkdownSource("MarkdownComponents/notes/SideNote.md.razor", "---\ntitle: A side note\norder: 3\nclass: aside\n---\n")]
public sealed class SideNote_md : ComponentBase, IComponent
{
    private MarkdownComponentHost? _host;
    private int _value;

    [CascadingParameter]
    private MarkdownOptions? Options { get; set; }

    protected override void OnInitialized() => _value = 7;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddMarkupContent(0, "---\ntitle: A side note\norder: 3\nclass: aside\n---\n\n# Side\n\nRead as **Markdown**, with ｜山《やま》 and the value ");
        builder.AddContent(1, _value);
        builder.AddMarkupContent(2, ".\n\n");
        builder.OpenComponent<MarkdownComponentTests.Aside>(3);
        builder.AddComponentParameter(4, "ChildContent", (RenderFragment)(inner => inner.AddMarkupContent(5, "\n  Inside *too*.\n")));
        builder.CloseComponent();
    }

    void IComponent.Attach(RenderHandle renderHandle)
        => _host = new MarkdownComponentHost(renderHandle, "MarkdownComponents/notes/SideNote.md.razor");

    Task IComponent.SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        return _host!.RenderAsync(BuildRenderTree, Options, OnInitialized, OnInitializedAsync, OnParametersSet, OnParametersSetAsync);
    }
}
