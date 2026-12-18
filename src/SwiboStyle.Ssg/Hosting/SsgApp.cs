using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace SwiboStyle.Ssg;

/// <summary>
/// A site described by one program: what is written at build time, and what is answered on request.
/// </summary>
/// <remarks>
/// <para>
/// The same program runs twice. At build time it writes the static files, and, when the site answers anything on request,
/// the site data and the list of routes for the host. Inside the rendering module it runs once at startup,
/// only to say which requests the site answers; <see cref="RunAsync"/> then hands the site to the module instead of writing files.
/// </para>
/// <para>
/// The module has no files and no network. Whatever the program does at build time only goes inside
/// <c>if (SsgApp.IsBuild)</c>, or behind <see cref="Data{T}"/>, so that it is left out of the module.
/// </para>
/// </remarks>
public sealed class SsgApp
{
    private const string BuildSwitch = "SwiboStyle.Ssg.SsgApp.IsBuild";

    private readonly SiteCommand? _command;
    private readonly SiteDataFile _data;
    private PageRenderer? _renderer;
    private StaticSite? _static;

    private SsgApp(SiteCommand? command, SiteDataFile data)
    {
        _command = command;
        _data = data;
        PageRenderer.AddRenderingServices(Services);
    }

    /// <summary>
    /// Whether the program is running at build time. <see langword="false"/> inside the rendering module,
    /// whose build sets it as a feature switch, so that code only reached when it is <see langword="true"/> is removed from the module.
    /// </summary>
    [FeatureSwitchDefinition(BuildSwitch)]
    public static bool IsBuild => !AppContext.TryGetSwitch(BuildSwitch, out var isBuild) || isBuild;

    /// <summary>The site that the program running in the rendering module handed over.</summary>
    internal static SsgApp? Handed { get; private set; }

    /// <summary>The site data that the host gave the rendering module.</summary>
    internal static byte[] ModuleData { get; set; } = [];

    /// <summary>The services of the site. Register them before the first use of <see cref="Static"/>.</summary>
    public IServiceCollection Services { get; } = new ServiceCollection();

    /// <summary>What the site answers on request: pages, forms, endpoints and tasks.</summary>
    public OnDemandRouter OnDemand { get; } = new();

    /// <summary>What the site writes at build time. Use it inside <c>if (SsgApp.IsBuild)</c>.</summary>
    public StaticSite Static => _static ??= new StaticSite(Renderer);

    internal PageRenderer Renderer => _renderer ??= new PageRenderer(Services);

    /// <summary>Starts describing a site.</summary>
    /// <param name="args">
    /// The arguments of the program. None, or <c>build</c>, writes the site; <c>--output</c> and <c>--worker</c> name the directories
    /// of the static files (<c>dist</c>) and of the files for the host (<c>worker</c>).
    /// <c>render &lt;path&gt; &lt;time&gt;</c> and <c>replay &lt;request file&gt;</c> answer one request from the written site data, exactly as the module must;
    /// the exit code is the <see cref="OnDemandStatus"/> of the answer.
    /// </param>
    /// <exception cref="ArgumentException">The arguments are not understood.</exception>
    public static SsgApp Create(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (!IsBuild)
        {
            return new(null, SiteDataFile.Parse(ModuleData));
        }

        var command = SiteCommand.Parse(args);
        return new(command, command.ReadsSiteData && File.Exists(command.SiteDataFile) ? SiteDataFile.Parse(File.ReadAllBytes(command.SiteDataFile)) : new());
    }

    /// <summary>
    /// Gives the data of one kind: collected now at build time, read from the site data inside the rendering module.
    /// It is also registered as a service, so components can inject it.
    /// </summary>
    public T Data<T>()
        where T : class, IBuildData<T>
    {
        var value = IsBuild && !_command!.ReadsSiteData ? Collect<T>() : _data.Get(T.JsonType);
        Services.AddSingleton(value);
        return value;
    }

    /// <summary>
    /// Does what the program was started for. End the program with <c>return await site.RunAsync();</c>.
    /// </summary>
    /// <returns>The exit code of the program.</returns>
    public Task<int> RunAsync()
    {
        if (IsBuild)
        {
            return _command!.RunAsync(this, _data);
        }

        Handed = this;
        return Task.FromResult(0);
    }

    private T Collect<T>()
        where T : class, IBuildData<T>
    {
        var value = T.Load();
        _data.Set(value, T.JsonType);
        return value;
    }
}
