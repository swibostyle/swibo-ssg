using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Tests;

public sealed class SsgAppTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "swibo-ssg-app-" + Guid.NewGuid().ToString("N"));

    private string Output => Path.Combine(_directory, "dist");

    private string Worker => Path.Combine(_directory, "worker");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task WritesStaticFilesOnlyForASiteThatAnswersNothingOnRequest()
    {
        var site = Create("build");
        site.Static.MapPage(EchoPage("/", "home"));

        Assert.Equal(0, await site.RunAsync());

        Assert.Contains("home", File.ReadAllText(Path.Combine(Output, "index.html")));
        Assert.False(Directory.Exists(Worker));
    }

    [Fact]
    public async Task WritesTheSiteDataAndTheRoutesForASiteThatAnswersOnRequest()
    {
        var site = Create();
        var motto = site.Data<Motto>();
        site.OnDemand.MapPost("/motto/", () => Results.Text(motto.Text));

        Assert.Equal(0, await site.RunAsync());

        Assert.Equal("{\"SwiboStyle.Ssg.Tests.Motto\":{\"Text\":\"" + motto.Text + "\"}}", File.ReadAllText(Path.Combine(Worker, "site-data.json")));
        Assert.Equal("""{"onDemand":[],"forms":["/motto/"]}""", File.ReadAllText(Path.Combine(Worker, "routes.json")));
    }

    [Fact]
    public async Task AnswersARequestFromTheWrittenDataInsteadOfCollectingAgain()
    {
        var built = Create();
        var collected = built.Data<Motto>();
        built.OnDemand.Map("/motto/", _ => null);
        await built.RunAsync();

        var replayed = Create("render", "/motto/", "2026-01-02T03:04:05Z");
        var read = replayed.Data<Motto>();

        Assert.Equal(collected, read);
        Assert.Same(read, replayed.Services.BuildServiceProvider().GetRequiredService<Motto>());
    }

    [Fact]
    public async Task ReportsARequestForAPageTheSiteDoesNotHave()
    {
        var built = Create();
        built.OnDemand.Map("/somewhere/", _ => null);
        await built.RunAsync();

        Assert.Equal((int)OnDemandStatus.NoSuchPage, await Create("render", "/nowhere/", "2026-01-02T03:04:05Z").RunAsync());
    }

    [Fact]
    public void RefusesArgumentsItDoesNotUnderstand()
        => Assert.Throws<ArgumentException>(() => SsgApp.Create(["deploy"]));

    private SsgApp Create(params string[] command) => SsgApp.Create([.. command, "--output", Output, "--worker", Worker]);

    private static Page EchoPage(string path, string text)
        => Page.Create<EchoPage>(path, new Dictionary<string, object?> { ["Text"] = text });
}

public sealed record Motto(string Text) : IBuildData<Motto>
{
    private static int _collected;

    public static JsonTypeInfo<Motto> JsonType => SsgAppJson.Default.Motto;

    public static Motto Load() => new($"collected {Interlocked.Increment(ref _collected)}");
}

[JsonSerializable(typeof(Motto))]
internal sealed partial class SsgAppJson : JsonSerializerContext;
