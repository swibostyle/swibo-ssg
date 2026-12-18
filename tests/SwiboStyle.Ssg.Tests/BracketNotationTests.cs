using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Tests;

public class BracketNotationTests
{
    private static readonly MarkdownOptions Ruby = new() { Ruby = true };
    private static readonly MarkdownOptions Emphasis = new() { DoubleBracketEmphasis = true };
    private static readonly MarkdownOptions Both = new() { Ruby = true, DoubleBracketEmphasis = true };

    [Theory]
    [InlineData("｜山田《やまだ》さん", "<p><ruby>山田<rp>（</rp><rt>やまだ</rt><rp>）</rp></ruby>さん</p>")]
    [InlineData("see |etc《et cetera》.", "<p>see <ruby>etc<rp>（</rp><rt>et cetera</rt><rp>）</rp></ruby>.</p>")]
    [InlineData("冴えた彼女《ヒロイン》だ", "<p>冴えた<ruby>彼女<rp>（</rp><rt>ヒロイン</rt><rp>）</rp></ruby>だ</p>")]
    [InlineData("時々《ときどき》", "<p><ruby>時々<rp>（</rp><rt>ときどき</rt><rp>）</rp></ruby></p>")]
    [InlineData("𠮷野《よしの》", "<p><ruby>𠮷野<rp>（</rp><rt>よしの</rt><rp>）</rp></ruby></p>")]
    [InlineData("｜a<b《c&d》", "<p><ruby>a&lt;b<rp>（</rp><rt>c&amp;d</rt><rp>）</rp></ruby></p>")]
    [InlineData("**｜強《つよ》い**", "<p><strong><ruby>強<rp>（</rp><rt>つよ</rt><rp>）</rp></ruby>い</strong></p>")]
    public void ReadsRuby(string markdown, string expectedHtml)
        => Assert.Equal(expectedHtml, Html(markdown, Ruby));

    [Theory]
    [InlineData("彼は｜《そう》言った", "<p>彼は《そう》言った</p>")]
    [InlineData("かな《かな》", "<p>かな《かな》</p>")]
    [InlineData("漢字《》", "<p>漢字《》</p>")]
    [InlineData("漢字《閉じない", "<p>漢字《閉じない</p>")]
    [InlineData("｜山田\n《やまだ》", "<p>｜山田《やまだ》</p>")]
    [InlineData("`｜山田《やまだ》`", "<p><code>｜山田《やまだ》</code></p>")]
    [InlineData("《《強調》》", "<p>《《強調》》</p>")]
    public void LeavesWhatIsNotRubyAsItIs(string markdown, string expectedHtml)
        => Assert.Equal(expectedHtml, Html(markdown, Ruby));

    [Fact]
    public void RefusesABaseOrAReadingThatIsTooLong()
    {
        var longBase = new string('字', 21);
        var longReading = new string('あ', 51);

        Assert.Equal($"<p>｜{longBase}《じ》</p>", Html($"｜{longBase}《じ》", Ruby));
        Assert.Equal($"<p>｜字《{longReading}》</p>", Html($"｜字《{longReading}》", Ruby));
        Assert.Contains("<ruby>" + new string('字', 20), Html($"｜{new string('字', 20)}《じ》", Ruby), StringComparison.Ordinal);
    }

    [Fact]
    public void KeepsATableATable()
    {
        var html = Html("| 名前 | 読み |\n| --- | --- |\n| 山田《やまだ》 | ｜etc《など》 |\n", Ruby);

        Assert.Contains("<table>", html, StringComparison.Ordinal);
        Assert.Contains("<td><ruby>山田<rp>（</rp><rt>やまだ</rt><rp>）</rp></ruby></td>", html, StringComparison.Ordinal);
        Assert.Contains("<td><ruby>etc<rp>（</rp><rt>など</rt><rp>）</rp></ruby></td>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("山へ《《柴刈り》》に", "<p>山へ<strong>柴刈り</strong>に</p>")]
    [InlineData("《《a<b》》", "<p><strong>a&lt;b</strong></p>")]
    [InlineData("《《閉じない》", "<p>《《閉じない》</p>")]
    [InlineData("《《》》", "<p>《《》》</p>")]
    [InlineData("漢字《かんじ》", "<p>漢字《かんじ》</p>")]
    public void ReadsDoubleBracketsAsStrongEmphasis(string markdown, string expectedHtml)
        => Assert.Equal(expectedHtml, Html(markdown, Emphasis));

    [Fact]
    public void ReadsBothInOneParagraph()
        => Assert.Equal(
            "<p><ruby>山<rp>（</rp><rt>やま</rt><rp>）</rp></ruby>へ<strong>柴刈り</strong>に</p>",
            Html("山《やま》へ《《柴刈り》》に", Both));

    [Fact]
    public void LeavesTheBracketsAloneUnlessTurnedOn()
        => Assert.Equal(
            "<p>｜山田《やまだ》と《《強調》》</p>",
            MarkdownTree.Convert("notes.md", "｜山田《やまだ》と《《強調》》").Html.TrimEnd());

    [Fact]
    public void TakesTheTitleFromTheBaseOfARuby()
        => Assert.Equal("山田の本", MarkdownTree.Convert("notes.md", "# ｜山田《やまだ》の本\n", Ruby).Title);

    [Fact]
    public void JoinsLinesAroundARuby()
        => Assert.Equal(
            "<p>今日は<ruby>晴<rp>（</rp><rt>は</rt><rp>）</rp></ruby>れ</p>",
            Html("今日は\n晴《は》れ", Ruby));

    private static string Html(string markdown, MarkdownOptions options)
        => MarkdownTree.Convert("notes.md", markdown, options).Html.TrimEnd();
}
