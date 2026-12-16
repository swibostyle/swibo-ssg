using System.Globalization;
using SwiboStyle.Ssg;
using SwiboStyle.Ssg.Docs;
using SwiboStyle.Ssg.Markdown;

return args switch
{
    ["build", var contentDirectory, var assetsDirectory, var outputDirectory, var siteDataFile, var routesFile]
        => await BuildAsync(contentDirectory, assetsDirectory, outputDirectory, siteDataFile, routesFile),
    ["render", var siteDataFile, var path, var now]
        => await RenderAsync(siteDataFile, path, now),
    ["submit", var siteDataFile, var submissionFile]
        => await SubmitAsync(siteDataFile, submissionFile),
    _ => Usage(),
};

static int Usage()
{
    Console.Error.WriteLine("""
        usage:
          build  <content directory> <assets directory> <output directory> <site data file> <routes file>
              Writes every static page and asset, the data that on-demand pages need, and the list of on-demand routes.
          render <site data file> <path> <time, ISO 8601>
              Writes one on-demand page to standard output, exactly as the on-demand host must render it.
          submit <site data file> <submission file>
              Writes the answer to one form submission to standard output, exactly as the on-demand host must give it.
              The file holds the submission as the host sends it to the rendering module, and in "results" the results
              of the host calls to hand in, in order. With fewer results than the form asks for, the next host call is written.
        """);
    return 1;
}

static async Task<int> BuildAsync(
    string contentDirectory, string assetsDirectory, string outputDirectory, string siteDataFile, string routesFile)
{
    var documents = MarkdownTree.Load(contentDirectory);
    var data = DocsSite.CreateData(documents);
    var site = new DocsSite(data);

    if (Directory.Exists(outputDirectory))
    {
        Directory.Delete(outputDirectory, recursive: true);
    }

    await using var renderer = new PageRenderer();
    var written = await StaticSiteGenerator.WritePagesAsync(site.StaticPages(documents), renderer, outputDirectory);
    var copied = StaticSiteGenerator
        .CopyFiles(contentDirectory, outputDirectory, file => !MarkdownTree.IsMarkdownFile(file))
        .Concat(StaticSiteGenerator.CopyFiles(assetsDirectory, outputDirectory));

    await WriteFileAsync(siteDataFile, data.ToJson());
    await WriteFileAsync(routesFile, RouteManifest.ToJson(site.Routes, site.FormRoutes));

    foreach (var file in written.Concat(copied))
    {
        Console.WriteLine(file);
    }

    return 0;
}

static async Task<int> RenderAsync(string siteDataFile, string path, string now)
{
    var site = new DocsSite(SiteData.FromJson(await File.ReadAllBytesAsync(siteDataFile)));
    var request = new OnDemandRequest(path, DateTimeOffset.Parse(now, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
    if (site.Resolve(request) is not { } page)
    {
        Console.Error.WriteLine($"No on-demand page at '{path}'.");
        return 2;
    }

    await using var renderer = new PageRenderer();
    using var output = Console.OpenStandardOutput();
    await output.WriteAsync(System.Text.Encoding.UTF8.GetBytes(await renderer.RenderAsync(page)));
    return 0;
}

static async Task<int> SubmitAsync(string siteDataFile, string submissionFile)
{
    var site = new DocsSite(SiteData.FromJson(await File.ReadAllBytesAsync(siteDataFile)));
    await using var renderer = new PageRenderer();
    var module = new OnDemandModule(site, renderer);
    var submission = await File.ReadAllBytesAsync(submissionFile);
    using var parsed = System.Text.Json.JsonDocument.Parse(submission);
    var result = module.Submit(submission);
    foreach (var handedIn in parsed.RootElement.GetProperty("results").EnumerateArray())
    {
        if (result.Status != OnDemandStatus.HostCallWanted)
        {
            Console.Error.WriteLine("The form was given more host call results than it asked for.");
            return (int)OnDemandStatus.Failed;
        }

        result = module.Resume(System.Text.Encoding.UTF8.GetBytes($$"""{"id":0,"result":{{handedIn.GetRawText()}}}"""));
    }

    using var output = Console.OpenStandardOutput();
    await output.WriteAsync(result.Body);
    return (int)result.Status;
}

static async Task WriteFileAsync(string file, byte[] content)
{
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
    await File.WriteAllBytesAsync(file, content);
}
