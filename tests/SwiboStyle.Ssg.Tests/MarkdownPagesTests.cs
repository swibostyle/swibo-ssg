using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public sealed class MarkdownPagesTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("swibo-ssg-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void ReadsFrontMatterAndLeavesItOutOfTheBody()
    {
        var document = MarkdownTree.Convert(
            "colophon.md",
            "---\ntitle: Colophon\norder: 900\nclass: vertical last-page\ninNavigation: true\n# a comment\nquoted: \"left: right\"\n---\n\n# About this book\n");

        Assert.Equal("Colophon", document.Title);
        Assert.Equal(["title", "order", "class", "inNavigation", "quoted"], document.Metadata.Keys);
        Assert.Equal(900, document.Metadata.GetInteger("order"));
        Assert.Equal("vertical last-page", document.Metadata.GetString("class"));
        Assert.True(document.Metadata.GetBoolean("inNavigation"));
        Assert.False(document.Metadata.GetBoolean("inGuide"));
        Assert.Equal("left: right", document.Metadata.GetString("quoted"));
        Assert.Null(document.Metadata.GetString("missing"));
        Assert.DoesNotContain("order", document.Html, StringComparison.Ordinal);
        Assert.Contains("About this book</h1>", document.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadsListsWrittenEitherWay()
    {
        var (metadata, body) = MarkdownMetadata.Split(
            "news.md",
            "---\ntags: [first, 'second, with a comma', \"third\"]\nauthors:\n  - Aoi\n  - 'Ren'\nempty: []\n---\nBody\n");

        Assert.Equal(["first", "second, with a comma", "third"], metadata.GetList("tags"));
        Assert.Equal(["Aoi", "Ren"], metadata.GetList("authors"));
        Assert.Empty(metadata.GetList("empty"));
        Assert.True(metadata.Contains("empty"));
        Assert.Equal("Body\n", body);
    }

    [Fact]
    public void KeepsEscapedQuotesInsideAListItem()
    {
        var (metadata, _) = MarkdownMetadata.Split(
            "news.md",
            "---\nsingle: ['it''s, fine', next]\ndouble: [\"say \\\"hi\\\", then\", next]\n---\nBody\n");

        Assert.Equal(["it's, fine", "next"], metadata.GetList("single"));
        Assert.Equal(["say \"hi\", then", "next"], metadata.GetList("double"));
    }

    [Fact]
    public void TakesAFileWithoutFrontMatterAsItIs()
    {
        var document = MarkdownTree.Convert("guide.md", "# Guide\n\n---\n\nAfter a rule.\n");

        Assert.Equal("Guide", document.Title);
        Assert.Empty(document.Metadata.Keys);
        Assert.Contains("<hr />", document.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("---\ntitle: Open\n", "guide.md(2)", "not closed")]
    [InlineData("---\nbook:\n  title: Nested\n---\n", "guide.md(3)", "nested keys")]
    [InlineData("---\njust text\n---\n", "guide.md(2)", "expected 'key: value'")]
    [InlineData("---\ntitle: A\ntitle: B\n---\n", "guide.md(3)", "written twice")]
    [InlineData("---\nsummary: |\n---\n", "guide.md(2)", "starting with '|'")]
    [InlineData("---\n- stray\n---\n", "guide.md(2)", "has to follow a key")]
    public void RefusesFrontMatterItDoesNotUnderstand(string markdown, string expectedPlace, string expectedReason)
    {
        var failure = Assert.Throws<FormatException>(() => MarkdownTree.Convert("guide.md", markdown));

        Assert.Contains(expectedPlace, failure.Message, StringComparison.Ordinal);
        Assert.Contains(expectedReason, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PutsWrittenClassesOnTheElementBefore()
    {
        var document = MarkdownTree.Convert(
            "character.md",
            "# Aoi\n\n## AOI the engineer {.reading}\n\n![](portrait.png){.wide}\n\n<div class=\"profile\">\n\n**Born** in spring.\n\n</div>\n");

        Assert.Contains("<h2 id=\"aoi-the-engineer\" class=\"reading\">AOI the engineer</h2>", document.Html, StringComparison.Ordinal);
        Assert.Contains("class=\"wide\"", document.Html, StringComparison.Ordinal);
        Assert.Contains("<strong>Born</strong>", document.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MapsTheMarkdownFilesOfADirectoryAsPagesDrawnByALayout()
    {
        var pages = Path.Combine(_directory, "Pages");
        Directory.CreateDirectory(Path.Combine(pages, "guide"));
        File.WriteAllText(Path.Combine(pages, "index.md"), "---\ntitle: Home\nclass: cover\n---\n\nSee the [guide](guide/start.md).\n");
        File.WriteAllText(Path.Combine(pages, "guide", "start.md"), "# Getting started\n");
        File.WriteAllText(Path.Combine(pages, "Counter.razor"), "@page \"/counter/\"\n");
        File.WriteAllText(Path.Combine(pages, "Notes.md.razor"), "# Not a plain Markdown file\n");
        await using var site = StaticSite.CreateBuilder().Build();

        var documents = site.MapMarkdownPages<MarkdownLayout>(pages);
        var output = Path.Combine(_directory, "dist");
        var written = await site.GenerateAsync(output);

        Assert.Equal(["/guide/start/", "/"], documents.Select(document => document.Path.Value));
        Assert.Equal(["guide/start/index.html", "index.html"], written.Order(StringComparer.Ordinal));
        Assert.Equal(
            "<!DOCTYPE html>\n<title>Home</title><body class=\"cover\"><p>See the <a href=\"/guide/start/\">guide</a>.</p>\n</body>",
            File.ReadAllText(Path.Combine(output, "index.html")));
    }

    [Theory]
    [InlineData(null, new[] { "/both/", "/not-print/" })]
    [InlineData("epub", new[] { "/both/", "/epub-only/", "/not-print/", "/several/" })]
    [InlineData("PRINT", new[] { "/both/", "/print-only/", "/several/" })]
    public async Task MapsOnlyTheFilesThatAreForTheTargetOfTheSite(string? target, string[] expectedPaths)
    {
        var pages = Path.Combine(_directory, "Pages");
        Directory.CreateDirectory(pages);
        File.WriteAllText(Path.Combine(pages, "both.md"), "Both\n");
        File.WriteAllText(Path.Combine(pages, "epub-only.md"), "---\nincludeIf: epub\n---\nEPUB\n");
        File.WriteAllText(Path.Combine(pages, "print-only.md"), "---\nincludeIf: print\n---\nPrint\n");
        File.WriteAllText(Path.Combine(pages, "not-print.md"), "---\nexcludeIf: print\n---\nNot print\n");
        File.WriteAllText(Path.Combine(pages, "several.md"), "---\nincludeIf: [epub, print]\n---\nSeveral\n");
        var builder = StaticSite.CreateBuilder();
        builder.Target = target;
        await using var site = builder.Build();

        var documents = site.MapMarkdownPages<MarkdownLayout>(pages);
        var written = await site.GenerateAsync(Path.Combine(_directory, "dist"));

        Assert.Equal(expectedPaths, documents.Select(document => document.Path.Value));
        Assert.Equal(expectedPaths.Length, written.Count);
    }
}

public sealed class MarkdownLayout : ComponentBase
{
    [Parameter, EditorRequired]
    public MarkdownDocument Document { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "title");
        builder.AddContent(1, Document.Title);
        builder.CloseElement();
        builder.OpenElement(2, "body");
        builder.AddAttribute(3, "class", Document.Metadata.GetString("class"));
        builder.AddMarkupContent(4, Document.Html);
        builder.CloseElement();
    }
}
