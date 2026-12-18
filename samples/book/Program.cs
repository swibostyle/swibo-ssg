using SwiboStyle.Ssg;
using SwiboStyle.Ssg.Epub;
using SwiboStyle.Ssg.Markdown;
using SwiboStyle.Ssg.Samples.Book;
using SwiboStyle.Ssg.Samples.Book.Components;

var epubFile = args.Length > 0 ? args[0] : "dist/book.epub";

await using var site = StaticSite.CreateBuilder().Build();
var chapters = site.MapMarkdownPages<ChapterPage>("Pages", Book.Markdown);
site.MapPages("/", "Pages/", typeof(Book).Assembly);
site.MapFiles("/", "Pages", file => !file.EndsWith(".md", StringComparison.Ordinal) && !file.EndsWith(".razor", StringComparison.Ordinal));

var files = await site.WriteEpubAsync(epubFile, new EpubBook
{
    Title = Book.Title,
    Identifier = "urn:uuid:5b0f6f0e-6f0b-4c53-9d0b-2f7f3f1f6a11",
    Language = "ja",
    Authors = ["架空 太郎"],
    Publisher = "見本出版",
    Modified = new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero),
    PageProgression = EpubPageProgression.RightToLeft,
    PrimaryWritingMode = "vertical-rl",
    CoverImage = "/image/cover.svg",
    ContentsTitle = "目次",
    Spine =
    [
        new("/xhtml/cover/", "表紙") { Landmark = "cover", InNavigation = false },
        .. EpubSpineItem.FromDocuments(chapters),
        new("/xhtml/column/", "コラム　灯りの数えかた"),
        new("/xhtml/colophon/", "奥付"),
    ],
});

Console.WriteLine($"Wrote {files.Count} files to {epubFile}.");
