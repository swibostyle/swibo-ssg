using System.Text;

namespace SwiboStyle.Ssg;

/// <summary>
/// The rendering module of a site described with <see cref="SsgApp"/>: what the functions it exports to its host do.
/// </summary>
/// <remarks>
/// The exported functions themselves come with the package as source, since they have to be compiled into the module.
/// They pass bytes here and hand the result back.
/// </remarks>
public static class EdgeHost
{
    private static OnDemandModule? _module;

    /// <summary>Runs the program of the site once, with the site data that the host has, and keeps the site it describes.</summary>
    /// <param name="siteData">The site data file written at build time.</param>
    /// <param name="program">Runs the entry point of the site's program.</param>
    public static OnDemandResult Initialize(ReadOnlySpan<byte> siteData, Func<Task> program)
    {
        ArgumentNullException.ThrowIfNull(program);
        try
        {
            SsgApp.ModuleData = siteData.ToArray();
            var run = program();
            if (!run.IsCompleted)
            {
                return Fail("The program of the site awaits something inside the rendering module, where nothing ever completes. Await at build time only, inside if (SsgApp.IsBuild).");
            }

            run.GetAwaiter().GetResult();
            var site = SsgApp.Handed ?? throw new InvalidOperationException("The program of the site ended without running the site. End it with: return await site.RunAsync();");
            _module = new OnDemandModule(site.OnDemand, site.Renderer);
            return new(OnDemandStatus.Rendered, []);
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <inheritdoc cref="OnDemandModule.Render"/>
    public static OnDemandResult Render(ReadOnlySpan<byte> request) => Module.Render(request);

    /// <inheritdoc cref="OnDemandModule.Submit"/>
    public static OnDemandResult Submit(ReadOnlySpan<byte> request) => Module.Submit(request);

    /// <inheritdoc cref="OnDemandModule.Resume"/>
    public static OnDemandResult Resume(ReadOnlySpan<byte> request) => Module.Resume(request);

    private static OnDemandModule Module => _module ?? throw new InvalidOperationException("The module is not initialized.");

    private static OnDemandResult Fail(string message) => new(OnDemandStatus.Failed, Encoding.UTF8.GetBytes(message));
}
