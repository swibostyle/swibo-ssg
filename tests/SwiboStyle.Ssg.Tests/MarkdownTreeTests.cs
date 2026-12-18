using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class MarkdownTreeTests
{
    [Theory]
    [InlineData("README.md", "/")]
    [InlineData("index.md", "/")]
    [InlineData("guide.md", "/guide/")]
    [InlineData("design/README.md", "/design/")]
    [InlineData("design/rendering.md", "/design/rendering/")]
    [InlineData("design/Guide.MD", "/design/Guide/")]
    public void MapsSourceFileToSitePath(string sourceFile, string expectedPath)
        => Assert.Equal(expectedPath, MarkdownTree.SitePathFor(sourceFile).Value);

    [Theory]
    [InlineData("README.md", "design/README.md", "/design/")]
    [InlineData("README.md", "design/", "/design/")]
    [InlineData("design/README.md", "rendering.md#paths", "/design/rendering/#paths")]
    [InlineData("design/rendering.md", "../README.md", "/")]
    [InlineData("design/rendering.md", "./images/figure.svg", "/design/images/figure.svg")]
    [InlineData("design/rendering.md", "#paths", "#paths")]
    [InlineData("design/rendering.md", "/design/", "/design/")]
    [InlineData("design/rendering.md", "https://example.com/a.md", "https://example.com/a.md")]
    [InlineData("design/rendering.md", "mailto:someone@example.com", "mailto:someone@example.com")]
    [InlineData("README.md", "../LICENSE", "../LICENSE")]
    public void RewritesLinksToSitePaths(string sourceFile, string url, string expected)
        => Assert.Equal(expected, MarkdownTree.RewriteLink(sourceFile, url));

    [Fact]
    public void ConvertsFileWithTitleAndRewrittenLinks()
    {
        var document = MarkdownTree.Convert(
            "design/README.md",
            "# 設計 `記録`\n\n[描画](rendering.md) を参照。\n\n| a | b |\n| --- | --- |\n| 1 | 2 |\n");

        Assert.Equal("/design/", document.Path.Value);
        Assert.Equal("設計 記録", document.Title);
        Assert.Contains("<a href=\"/design/rendering/\">描画</a>", document.Html);
        Assert.Contains("<table>", document.Html);
        Assert.Contains("<h1 id=\"設計-記録\">", document.Html);
    }

    [Theory]
    [InlineData("文の途中で、\n折り返す。", "<p>文の途中で、折り返す。</p>")]
    [InlineData("first line\nsecond line", "<p>first line\nsecond line</p>")]
    [InlineData("日本語の後に\nEnglish が続く", "<p>日本語の後に\nEnglish が続く</p>")]
    public void JoinsWrappedLinesOnlyBetweenCharactersWrittenWithoutSpaces(string markdown, string expectedHtml)
        => Assert.Equal(expectedHtml, MarkdownTree.Convert("notes.md", markdown).Html.TrimEnd());

    [Fact]
    public void KeepsLineBreaksWhenTheOptionIsOn()
    {
        var options = new MarkdownOptions { HardLineBreaks = true };

        Assert.Equal(
            "<p>「一行目」<br />\n「二行目」<br />\n地の文</p>",
            MarkdownTree.Convert("novel.md", "「一行目」\n「二行目」\n地の文\n", options).Html.TrimEnd());
        Assert.Equal(
            "<p>一行目二行目</p>",
            MarkdownTree.Convert("novel.md", "一行目\n二行目\n").Html.TrimEnd());
    }

    [Fact]
    public void UsesFileNameAsTitleWhenThereIsNoHeading()
        => Assert.Equal("notes", MarkdownTree.Convert("notes.md", "text only").Title);

    [Fact]
    public void LoadsMarkdownFilesWhateverTheCaseOfTheExtension()
    {
        var directory = Directory.CreateTempSubdirectory("swibo-ssg-tests-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "README.md"), "# Home");
            File.WriteAllText(Path.Combine(directory, "guide.MD"), "# Guide");
            File.WriteAllText(Path.Combine(directory, "figure.svg"), "<svg/>");

            var documents = MarkdownTree.Load(directory);

            Assert.Equal(["README.md", "guide.MD"], documents.Select(document => document.SourceFile));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
