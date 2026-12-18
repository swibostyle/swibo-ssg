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
            ["replay", var file] => new(SiteCommandKind.Replay, output, worker, [file]),
            _ => throw new ArgumentException(
                "usage: [build] | render <path> <time, ISO 8601> | replay <request file>, each with [--output <directory>] [--worker <directory>]",
                nameof(args)),
        };
    }

    public Task<int> RunAsync(SsgApp site, SiteDataFile data) => Kind switch
    {
        SiteCommandKind.Build => BuildAsync(site, data),
        SiteCommandKind.Render => RenderAsync(site),
        _ => ReplayAsync(site),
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

    private Task<int> RenderAsync(SsgApp site)
        => WriteAsync(new OnDemandModule(site.OnDemand, site.Renderer).Render(RequestJson.Render(Operands[0], Operands[1])));

    /// <summary>
    /// Answers the request in a file, which holds it as the host sends it to the rendering module, and in <c>results</c>
    /// the results of the host calls to hand in, in order. With fewer results than are asked for, the next host call is written.
    /// A request with <c>render</c> set asks for a page; any other is a submission.
    /// </summary>
    private async Task<int> ReplayAsync(SsgApp site)
    {
        var module = new OnDemandModule(site.OnDemand, site.Renderer);
        var request = await File.ReadAllBytesAsync(Operands[0]);
        using var parsed = JsonDocument.Parse(request);
        var result = parsed.RootElement.TryGetProperty("render", out var render) && render.ValueKind == JsonValueKind.True
            ? module.Render(request)
            : module.Submit(request);
        foreach (var handedIn in parsed.RootElement.GetProperty("results").EnumerateArray())
        {
            if (result.Status != OnDemandStatus.HostCallWanted)
            {
                Console.Error.WriteLine("The request was given more host call results than it asked for.");
                return (int)OnDemandStatus.Failed;
            }

            result = module.Resume(Encoding.UTF8.GetBytes($$"""{"id":0,"result":{{handedIn.GetRawText()}}}"""));
        }

        return await WriteAsync(result);
    }

    private static async Task<int> WriteAsync(OnDemandResult result)
    {
        using var output = Console.OpenStandardOutput();
        await output.WriteAsync(result.Body);
        return (int)result.Status;
    }
}

internal static class RequestJson
{
    public static byte[] Render(string path, string now)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("path", path);
            writer.WriteString("now", now);
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }
}

internal enum SiteCommandKind
{
    Build,
    Render,
    Replay,
}
