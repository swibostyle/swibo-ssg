using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SwiboStyle.Ssg;

/// <summary>
/// What the program of a site was started for at build time.
/// </summary>
internal sealed record SiteCommand(SiteCommandKind Kind, string OutputDirectory, string WorkerDirectory, string[] Operands)
{
    private const string SiteDataName = "site-data.json";
    private const string RoutesName = "routes.json";

    public bool ReadsSiteData => Kind != SiteCommandKind.Build;

    public string SiteDataFile => Path.Combine(WorkerDirectory, SiteDataName);

    public static SiteCommand Parse(string[] args)
    {
        var output = "dist";
        var worker = "worker";
        var words = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--output" when i + 1 < args.Length:
                    output = args[++i];
                    break;
                case "--worker" when i + 1 < args.Length:
                    worker = args[++i];
                    break;
                default:
                    words.Add(args[i]);
                    break;
            }
        }

        return words switch
        {
            [] or ["build"] => new(SiteCommandKind.Build, output, worker, []),
            ["render", var path, var now] => new(SiteCommandKind.Render, output, worker, [path, now]),
            ["submit", var file] => new(SiteCommandKind.Submit, output, worker, [file]),
            _ => throw new ArgumentException(
                "usage: [build] | render <path> <time, ISO 8601> | submit <submission file>, each with [--output <directory>] [--worker <directory>]",
                nameof(args)),
        };
    }

    public Task<int> RunAsync(SsgApp site, SiteDataFile data) => Kind switch
    {
        SiteCommandKind.Build => BuildAsync(site, data),
        SiteCommandKind.Render => RenderAsync(site),
        _ => SubmitAsync(site),
    };

    private async Task<int> BuildAsync(SsgApp site, SiteDataFile data)
    {
        var written = await site.Static.GenerateAsync(OutputDirectory);
        if (site.OnDemand.Routes.Count + site.OnDemand.FormRoutes.Count > 0)
        {
            Directory.CreateDirectory(WorkerDirectory);
            await File.WriteAllBytesAsync(SiteDataFile, data.ToJson());
            await File.WriteAllBytesAsync(Path.Combine(WorkerDirectory, RoutesName), RouteManifest.ToJson(site.OnDemand.Routes, site.OnDemand.FormRoutes));
        }

        foreach (var file in written)
        {
            Console.WriteLine(file);
        }

        return 0;
    }

    private async Task<int> RenderAsync(SsgApp site)
    {
        var request = new OnDemandRequest(Operands[0], DateTimeOffset.Parse(Operands[1], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
        if (site.OnDemand.Resolve(request) is not { } page)
        {
            Console.Error.WriteLine($"No on-demand page at '{request.Path}'.");
            return 2;
        }

        await WriteAsync(Encoding.UTF8.GetBytes(await site.Renderer.RenderAsync(page)));
        return 0;
    }

    /// <summary>
    /// Answers the submission in a file, which holds it as the host sends it to the rendering module, and in <c>results</c>
    /// the results of the host calls to hand in, in order. With fewer results than the handler asks for, the next host call is written.
    /// </summary>
    private async Task<int> SubmitAsync(SsgApp site)
    {
        var module = new OnDemandModule(site.OnDemand, site.Renderer);
        var submission = await File.ReadAllBytesAsync(Operands[0]);
        using var parsed = JsonDocument.Parse(submission);
        var result = module.Submit(submission);
        foreach (var handedIn in parsed.RootElement.GetProperty("results").EnumerateArray())
        {
            if (result.Status != OnDemandStatus.HostCallWanted)
            {
                Console.Error.WriteLine("The submission was given more host call results than it asked for.");
                return (int)OnDemandStatus.Failed;
            }

            result = module.Resume(Encoding.UTF8.GetBytes($$"""{"id":0,"result":{{handedIn.GetRawText()}}}"""));
        }

        await WriteAsync(result.Body);
        return (int)result.Status;
    }

    private static async Task WriteAsync(byte[] bytes)
    {
        using var output = Console.OpenStandardOutput();
        await output.WriteAsync(bytes);
    }
}

internal enum SiteCommandKind
{
    Build,
    Render,
    Submit,
}
