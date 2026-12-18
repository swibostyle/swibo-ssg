using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;

namespace SwiboStyle.Ssg;

/// <summary>
/// A page being rendered on request, which may be waiting for its host between two calls of the rendering module.
/// </summary>
/// <remarks>
/// Nothing here awaits, because nothing would continue it: the rendering module has no thread pool.
/// A component continues only where the renderer's synchronization context is current, so that is where
/// the page is started and where the result of a host call is handed in. Whatever the component awaited then continues in place.
/// </remarks>
internal sealed class PageRendering
{
    private readonly AsyncServiceScope _scope;
    private readonly HtmlRenderer _renderer;
    private readonly string _doctype;
    private HtmlRootComponent _root;

    public PageRendering(AsyncServiceScope scope, HtmlRenderer renderer, Page page, string doctype)
    {
        _scope = scope;
        _renderer = renderer;
        _doctype = doctype;
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>(page.Parameters));
        try
        {
            InRenderer(() => _root = renderer.BeginRenderingComponent(page.Component, parameters));
        }
        catch
        {
            // Nobody holds a rendering whose page failed to start, so nobody else would release it.
            Abandon();
            throw;
        }
    }

    /// <summary>Whether no component of the page is waiting any more.</summary>
    public bool IsCompleted => _root.QuiescenceTask.IsCompleted;

    /// <summary>Runs what completes something a component awaits, so that the component continues before this returns.</summary>
    /// <exception cref="InvalidOperationException">The renderer is busy, which it never is between two calls of the module.</exception>
    public void InRenderer(Action action)
    {
        var done = _renderer.Dispatcher.InvokeAsync(action);
        if (!done.IsCompleted)
        {
            throw new InvalidOperationException("The renderer of the page was busy when it was asked to continue.");
        }

        done.GetAwaiter().GetResult();
    }

    /// <summary>Gives the HTML document of the completed page, and releases what rendering it held.</summary>
    public string Finish()
    {
        var html = "";
        try
        {
            InRenderer(() =>
            {
                _root.QuiescenceTask.GetAwaiter().GetResult();
                html = _doctype + _root.ToHtmlString();
            });
        }
        finally
        {
            Abandon();
        }

        return html;
    }

    /// <summary>Releases what rendering the page held.</summary>
    public void Abandon()
    {
        _ = _renderer.DisposeAsync();
        _ = _scope.DisposeAsync();
    }
}
