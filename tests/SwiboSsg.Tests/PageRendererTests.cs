namespace SwiboSsg.Tests;

public class PageRendererTests
{
    [Fact]
    public async Task RendersDocumentWithParametersAfterAsyncWorkFinishes()
    {
        await using var renderer = new PageRenderer();
        var page = Page.Create<Greeting>("/", new Dictionary<string, object?> { ["Name"] = "こんにちは <world>" });

        var html = await renderer.RenderAsync(page);

        Assert.Equal("<!DOCTYPE html>\n<p data-state=\"loaded\">こんにちは &lt;world&gt;</p>", html);
    }
}
