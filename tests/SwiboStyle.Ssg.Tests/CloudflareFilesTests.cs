using SwiboStyle.Ssg.Cloudflare;

namespace SwiboStyle.Ssg.Tests;

public class CloudflareFilesTests
{
    [Fact]
    public void WritesOneRedirectOnEachLineInTheGivenOrder()
    {
        var file = CloudflareFiles.Redirects(
        [
            new("/old/", "/new/"),
            new("/notes/*", "https://notes.example.com/:splat", 302),
        ]);

        Assert.Equal("/old/ /new/ 301\n/notes/* https://notes.example.com/:splat 302\n", file);
    }

    [Theory]
    [InlineData("old/", "/new/", 301)]
    [InlineData("/old page/", "/new/", 301)]
    [InlineData("/old/", "/new\n/other/ /stolen/", 301)]
    [InlineData("/old/", "", 301)]
    [InlineData("/old/", "/new/", 200)]
    [InlineData("/old/", "/new/", 404)]
    public void RejectsARedirectThatIsNotOneValidLine(string from, string to, int status)
        => Assert.Throws<ArgumentException>(() => CloudflareFiles.Redirects([new(from, to, status)]));

    [Fact]
    public void RejectsARedirectLongerThanALine()
        => Assert.Throws<ArgumentException>(() => CloudflareFiles.Redirects([new("/old/", "/" + new string('a', 1000))]));

    [Fact]
    public void RejectsMoreRedirectsThanThePlatformAccepts()
    {
        var withWildcards = Enumerable.Range(0, 101).Select(index => new CloudflareRedirect($"/old{index}/*", "/new/:splat"));
        var withoutWildcards = Enumerable.Range(0, 2000).Select(index => new CloudflareRedirect($"/old{index}/", "/new/"));

        Assert.Throws<ArgumentException>(() => CloudflareFiles.Redirects(withWildcards));
        Assert.Contains("/old1999/ /new/ 301\n", CloudflareFiles.Redirects(withoutWildcards), StringComparison.Ordinal);
    }

    [Fact]
    public void WritesTheHeadersOfEachRuleBelowItsPattern()
    {
        var file = CloudflareFiles.Headers(
        [
            new("/images/*", "Cache-Control", "public, max-age=86400"),
            new("/*", [new("X-Frame-Options", "DENY"), new("Referrer-Policy", "no-referrer")]),
        ]);

        Assert.Equal("/images/*\n  Cache-Control: public, max-age=86400\n/*\n  X-Frame-Options: DENY\n  Referrer-Policy: no-referrer\n", file);
    }

    [Theory]
    [InlineData("/images/ *", "Cache-Control", "no-store")]
    [InlineData("# /images/*", "Cache-Control", "no-store")]
    [InlineData("/images/*", "", "no-store")]
    [InlineData("/images/*", "Cache Control", "no-store")]
    [InlineData("/images/*", "Cache-Control:", "no-store")]
    [InlineData("/images/*", "Cache-Control", "no-store\n/*")]
    [InlineData("/images/*", "Cache-Control", " no-store")]
    public void RejectsAHeaderThatIsNotOneValidLine(string pattern, string name, string value)
        => Assert.Throws<ArgumentException>(() => CloudflareFiles.Headers([new(pattern, name, value)]));

    [Fact]
    public void RejectsARuleWithoutHeadersAndMoreRulesThanThePlatformAccepts()
    {
        Assert.Throws<ArgumentException>(() => CloudflareFiles.Headers([new("/*", [])]));
        Assert.Throws<ArgumentException>(() => CloudflareFiles.Headers(
            Enumerable.Range(0, 101).Select(index => new CloudflareHeaderRule($"/{index}/*", "Cache-Control", "no-store"))));
    }

    [Fact]
    public async Task MapsTheFilesAsGeneratedOutputsOfASite()
    {
        var directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using var site = StaticSite.CreateBuilder().Build();
            site.MapCloudflareRedirects([new("/old/", "/new/")])
                .MapCloudflareHeaders([new("/images/*", "Cache-Control", "no-store")]);

            var written = await site.GenerateAsync(directory);

            Assert.Equal(["_redirects", "_headers"], written);
            Assert.Equal("/old/ /new/ 301\n", await File.ReadAllTextAsync(Path.Combine(directory, "_redirects")));
            Assert.Equal("/images/*\n  Cache-Control: no-store\n", await File.ReadAllTextAsync(Path.Combine(directory, "_headers")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
