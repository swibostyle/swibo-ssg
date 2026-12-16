using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SwiboStyle.Ssg;

/// <summary>
/// Renders pages to complete HTML documents, without a web server.
/// </summary>
/// <remarks>
/// The same renderer serves both build-time generation of every page and on-demand rendering of a single page.
/// </remarks>
public sealed class PageRenderer : IAsyncDisposable
{
    private const string Doctype = "<!DOCTYPE html>\n";

    private readonly ServiceProvider _services;

    /// <summary>Creates a renderer.</summary>
    /// <param name="configureServices">Registers services that the components inject.</param>
    public PageRenderer(Action<IServiceCollection>? configureServices = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));
        configureServices?.Invoke(services);
        _services = services.BuildServiceProvider();
    }

    /// <summary>Renders a page to an HTML document, after all asynchronous work in its components has finished.</summary>
    /// <remarks>
    /// Each page gets its own service scope and component tree. Both are disposed before this method returns,
    /// so memory does not grow with the number of pages rendered.
    /// </remarks>
    public async Task<string> RenderAsync(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        await using var scope = _services.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider, _services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>(page.Parameters));
            var root = await renderer.RenderComponentAsync(page.Component, parameters);
            return Doctype + root.ToHtmlString();
        });
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
