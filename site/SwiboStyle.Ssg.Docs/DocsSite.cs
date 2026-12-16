using System.Globalization;
using SwiboStyle.Ssg.Docs.Components;
using SwiboStyle.Ssg.Forms;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Docs;

/// <summary>
/// The documentation site: which pages exist, and which component renders each one.
/// </summary>
public sealed class DocsSite : IOnDemandSite, IFormSite
{
    /// <summary>The path of the page that demonstrates rendering on request, as its <c>@page</c> directive declares it.</summary>
    public const string OnDemandDemoPath = "/on-demand/";

    /// <summary>The path of the page that demonstrates a form, as its <c>@page</c> directive declares it.</summary>
    public const string FormDemoPath = "/form/";

    /// <summary>The longest name the form demo accepts, in characters.</summary>
    public const int FormDemoNameLength = 20;

    private const string OnDemandDemoTitle = "求められたときに描画するページ";
    private const string FormDemoTitle = "フォームを受け付けるページ";
    private const string LastSubmissionKey = "form-demo-last-submission";
    private static readonly TimeSpan LastSubmissionLifetime = TimeSpan.FromMinutes(10);

    private readonly SiteData _data;
    private readonly OnDemandRouter _router;

    /// <summary>Creates the site from data prepared at build time.</summary>
    public DocsSite(SiteData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
        _router = new OnDemandRouter()
            .MapPage<OnDemandDemoPage>(context => new Dictionary<string, object?>
            {
                ["Title"] = OnDemandDemoTitle,
                ["RenderedAt"] = context.Request.Now,
                ["Navigation"] = _data.Navigation,
            })
            .MapPage<FormDemoPage>(_ => FormDemoParameters())
            .MapForm(FormDemoPath, AnswerFormDemo);
    }

    /// <inheritdoc />
    public IReadOnlyList<RoutePattern> Routes => _router.Routes;

    /// <inheritdoc />
    public IReadOnlyList<RoutePattern> FormRoutes => _router.FormRoutes;

    /// <summary>Builds the site data from the documents, adding the pages that have no document.</summary>
    public static SiteData CreateData(IEnumerable<MarkdownDocument> documents)
        => new(NavigationEntry.From(documents)
            .Append(new NavigationEntry(OnDemandDemoPath, OnDemandDemoTitle, 1))
            .Append(new NavigationEntry(FormDemoPath, FormDemoTitle, 1))
            .ToList());

    /// <summary>The pages written at build time.</summary>
    public IEnumerable<Page> StaticPages(IEnumerable<MarkdownDocument> documents)
        => documents
            .Select(document => Page.Create<DocPage>(
                document.Path.Value,
                new Dictionary<string, object?> { ["Document"] = document, ["Navigation"] = _data.Navigation }))
            .Append(Page.FromRoute<NotFoundPage>(new Dictionary<string, object?> { ["Navigation"] = _data.Navigation }));

    /// <inheritdoc />
    public Page? Resolve(OnDemandRequest request) => _router.Resolve(request);

    /// <inheritdoc />
    public FormResponse? Submit(string path, DateTimeOffset now, FormFields fields) => _router.Submit(path, now, fields);

    private FormResponse AnswerFormDemo(FormSubmission submission)
    {
        var name = submission.Fields["name"].Trim();
        if (name.Length is 0 or > FormDemoNameLength)
        {
            var error = name.Length == 0 ? "呼び名を入れてください。" : $"呼び名は {FormDemoNameLength} 文字までにしてください。";
            return ShowFormDemo(new() { ["Name"] = name, ["Error"] = error });
        }

        var now = submission.Now.ToString("O", CultureInfo.InvariantCulture);
        return FormResponse.After(HostCall.Recall(LastSubmissionKey), recalled =>
            FormResponse.After(HostCall.Remember(LastSubmissionKey, now, LastSubmissionLifetime), _ =>
                ShowFormDemo(new() { ["Greeting"] = new FormDemoGreeting(name, ParseTime(recalled.Body)) })));
    }

    private FormResponse ShowFormDemo(Dictionary<string, object?> parameters)
        => FormResponse.Show(Page.Create<FormDemoPage>(FormDemoPath, FormDemoParameters(parameters)));

    private Dictionary<string, object?> FormDemoParameters(Dictionary<string, object?>? parameters = null)
        => new(parameters ?? [])
        {
            ["Title"] = FormDemoTitle,
            ["Navigation"] = _data.Navigation,
        };

    private static DateTimeOffset? ParseTime(string? text)
        => DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;
}
