namespace SwiboStyle.Ssg.Tests;

public sealed class StaticSiteGeneratorTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("swibo-ssg-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task WritesEachPageToItsFile()
    {
        await using var renderer = new PageRenderer();
        Page[] pages =
        [
            Page.Create<Greeting>("/", Named("home")),
            Page.Create<Greeting>("/guide/start/", Named("start")),
            Page.Create<Greeting>("/404.html", Named("missing")),
        ];

        var written = await StaticSiteGenerator.WritePagesAsync(pages, renderer, _directory);

        Assert.Equal(["index.html", "guide/start/index.html", "404.html"], written);
        Assert.Contains(">start</p>", File.ReadAllText(Path.Combine(_directory, "guide", "start", "index.html")));
    }

    [Fact]
    public async Task RejectsTwoPagesWithTheSamePath()
    {
        await using var renderer = new PageRenderer();
        Page[] pages = [Page.Create<Greeting>("/a/", Named("one")), Page.Create<Greeting>("/a/", Named("two"))];

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => StaticSiteGenerator.WritePagesAsync(pages, renderer, _directory));
    }

    [Fact]
    public void CopiesOnlyIncludedFilesKeepingRelativePaths()
    {
        var source = Path.Combine(_directory, "source");
        var output = Path.Combine(_directory, "output");
        Directory.CreateDirectory(Path.Combine(source, "images"));
        File.WriteAllText(Path.Combine(source, "page.md"), "text");
        File.WriteAllText(Path.Combine(source, "images", "figure.svg"), "<svg/>");

        var copied = StaticSiteGenerator.CopyFiles(source, output, file => !file.EndsWith(".md"));

        Assert.Equal(["images/figure.svg"], copied);
        Assert.True(File.Exists(Path.Combine(output, "images", "figure.svg")));
        Assert.False(File.Exists(Path.Combine(output, "page.md")));
    }

    private static Dictionary<string, object?> Named(string name) => new() { ["Name"] = name };
}
