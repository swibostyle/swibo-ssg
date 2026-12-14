using SwiboSsg;
using SwiboSsg.Docs;
using SwiboSsg.Docs.Components;
using SwiboSsg.Markdown;

if (args.Length != 3)
{
    Console.Error.WriteLine("usage: SwiboSsg.Docs <content directory> <assets directory> <output directory>");
    return 1;
}

var (contentDirectory, assetsDirectory, outputDirectory) = (args[0], args[1], args[2]);

var documents = MarkdownTree.Load(contentDirectory);
var navigation = NavigationEntry.From(documents);

var pages = documents
    .Select(document => Page.Create<DocPage>(
        document.Path.Value,
        new Dictionary<string, object?> { ["Document"] = document, ["Navigation"] = navigation }))
    .Append(Page.Create<NotFoundPage>(
        "/404.html",
        new Dictionary<string, object?> { ["Navigation"] = navigation }));

if (Directory.Exists(outputDirectory))
{
    Directory.Delete(outputDirectory, recursive: true);
}

await using var renderer = new PageRenderer();
var written = await StaticSiteGenerator.WritePagesAsync(pages, renderer, outputDirectory);
var copied = StaticSiteGenerator
    .CopyFiles(contentDirectory, outputDirectory, file => !file.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
    .Concat(StaticSiteGenerator.CopyFiles(assetsDirectory, outputDirectory));

foreach (var file in written.Concat(copied))
{
    Console.WriteLine(file);
}

return 0;
