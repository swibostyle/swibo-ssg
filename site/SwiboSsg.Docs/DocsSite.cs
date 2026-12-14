using SwiboSsg.Docs.Components;
using SwiboSsg.Markdown;

namespace SwiboSsg.Docs;

/// <summary>
/// The documentation site: which pages exist, and which component renders each one.
/// </summary>
public sealed class DocsSite : IOnDemandSite
{
    /// <summary>The path of the page that demonstrates rendering on request.</summary>
    public const string OnDemandDemoPath = "/on-demand/";

    private const string OnDemandDemoTitle = "求められたときに描画するページ";

    private readonly SiteData _data;

    /// <summary>Creates the site from data prepared at build time.</summary>
    public DocsSite(SiteData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
    }

    /// <summary>Builds the site data from the documents, adding the pages that have no document.</summary>
    public static SiteData CreateData(IEnumerable<MarkdownDocument> documents)
        => new(NavigationEntry.From(documents)
            .Append(new NavigationEntry(OnDemandDemoPath, OnDemandDemoTitle, 1))
            .ToList());

    /// <summary>The pages written at build time.</summary>
    public IEnumerable<Page> StaticPages(IEnumerable<MarkdownDocument> documents)
        => documents
            .Select(document => Page.Create<DocPage>(
                document.Path.Value,
                new Dictionary<string, object?> { ["Document"] = document, ["Navigation"] = _data.Navigation }))
            .Append(Page.Create<NotFoundPage>(
                "/404.html",
                new Dictionary<string, object?> { ["Navigation"] = _data.Navigation }));

    /// <inheritdoc />
    public Page? Resolve(OnDemandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Path == OnDemandDemoPath
            ? Page.Create<OnDemandDemoPage>(
                OnDemandDemoPath,
                new Dictionary<string, object?>
                {
                    ["Title"] = OnDemandDemoTitle,
                    ["RenderedAt"] = request.Now,
                    ["Navigation"] = _data.Navigation,
                })
            : null;
    }
}
