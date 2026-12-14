using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace SwiboSsg;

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
    private readonly HtmlRenderer _renderer;

    /// <summary>Creates a renderer.</summary>
    /// <param name="configureServices">Registers services that the components inject.</param>
    public PageRenderer(Action<IServiceCollection>? configureServices = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));
        configureServices?.Invoke(services);
        _services = services.BuildServiceProvider();
        _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
    }

    /// <summary>Renders a page to an HTML document, after all asynchronous work in its components has finished.</summary>
    public Task<string> RenderAsync(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>(page.Parameters));
            var root = await _renderer.RenderComponentAsync(page.Component, parameters);
            return Doctype + root.ToHtmlString();
        });
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _services.DisposeAsync();
    }
}
