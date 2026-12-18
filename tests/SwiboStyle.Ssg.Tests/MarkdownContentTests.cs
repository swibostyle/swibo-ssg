using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class MarkdownContentTests
{
    [Fact]
    public async Task ReadsTheTextAsMarkdownAndKeepsTheComponentsInIt()
    {
        var html = await Render(builder =>
        {
            builder.AddMarkupContent(0, "\n\n# Heading\n\nA **bold** word, the value ");
            builder.AddContent(1, "<4>");
            builder.AddMarkupContent(2, ", and\n\n");
            builder.OpenComponent<Box>(3);
            builder.AddComponentParameter(4, nameof(Box.Title), "Note");
            builder.AddComponentParameter(5, nameof(Box.ChildContent), (RenderFragment)(inner =>
            {
                inner.AddMarkupContent(6, "\n    Inside is *Markdown* too.\n\n    - one\n    - two\n");
            }));
            builder.CloseComponent();
            builder.AddMarkupContent(7, "\n\nAfter.\n");
        });

        Assert.Equal(
            "<h1 id=\"heading\">Heading</h1>\n<p>A <strong>bold</strong> word, the value &lt;4&gt;, and</p>\n"
            + "<aside title=\"Note\"><p>Inside is <em>Markdown</em> too.</p>\n<ul>\n<li>one</li>\n<li>two</li>\n</ul>\n</aside>\n"
            + "<p>After.</p>\n",
            html);
    }

    [Fact]
    public async Task KeepsAnElementWithComputedPartsAsItIs()
    {
        var html = await Render(builder =>
        {
            builder.AddMarkupContent(0, "See ");
            builder.OpenElement(1, "span");
            builder.AddAttribute(2, "class", "mark");
            builder.AddMarkupContent(3, "**not Markdown**");
            builder.CloseElement();
            builder.AddMarkupContent(4, " here.");
        });

        Assert.Equal("<p>See <span class=\"mark\">**not Markdown**</span> here.</p>\n", html);
    }

    [Fact]
    public async Task ReadsTheNotationsItsOptionsTurnOn()
    {
        var html = await Render(
            builder => builder.AddMarkupContent(0, "｜山田《やまだ》"),
            new MarkdownOptions { Ruby = true });

        Assert.Equal("<p><ruby>山田<rp>（</rp><rt>やまだ</rt><rp>）</rp></ruby></p>\n", html);
    }

    [Fact]
    public async Task ReadsALineThatStartsWithAComputedValue()
    {
        var html = await Render(builder =>
        {
            builder.AddContent(0, "Four");
            builder.AddMarkupContent(1, " is **enough**, as in `");
            builder.AddContent(2, 4);
            builder.AddMarkupContent(3, "`.\n\n");
            builder.OpenComponent<Box>(4);
            builder.CloseComponent();
            builder.AddMarkupContent(5, " follows.");
        });

        Assert.Equal("<p>Four is <strong>enough</strong>, as in <code>4</code>.</p>\n<p><aside></aside> follows.</p>\n", html);
    }

    [Fact]
    public async Task RefusesAValueWhereMarkdownChangesTheText()
    {
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Render(builder =>
        {
            builder.AddMarkupContent(0, "[link](/to/");
            builder.AddContent(1, "page");
            builder.AddMarkupContent(2, "/)");
        }));

        Assert.StartsWith("A component or a computed value is written where Markdown does not keep text as it is", failure.Message, StringComparison.Ordinal);
    }

    private static async Task<string> Render(RenderFragment content, MarkdownOptions? options = null)
    {
        await using var renderer = new PageRenderer();
        var html = await renderer.RenderAsync(Page.Create<MarkdownContent>(
            "/page/",
            new Dictionary<string, object?> { [nameof(MarkdownContent.ChildContent)] = content, [nameof(MarkdownContent.Options)] = options }));
        return html.Replace("<!DOCTYPE html>\n", "", StringComparison.Ordinal);
    }

    private sealed class Box : ComponentBase
    {
        [Parameter]
        public string? Title { get; set; }

        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "aside");
            builder.AddAttribute(1, "title", Title);
            builder.AddContent(2, ChildContent);
            builder.CloseElement();
        }
    }
}
