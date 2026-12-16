using SwiboStyle.Ssg;
using SwiboStyle.Ssg.Docs;
using SwiboStyle.Ssg.Docs.Components;
using SwiboStyle.Ssg.Docs.Pages;
using SwiboStyle.Ssg.Markdown;

var site = SsgApp.Create(args);
site.Data<SiteData>();

site.OnDemand
    .MapPage<OnDemand>(context => new Dictionary<string, object?> { ["RenderedAt"] = context.Request.Now })
    .MapPage<Form>()
    .MapPost(Form.PagePath, FormHandler.AnswerAsync);

if (SsgApp.IsBuild)
{
    foreach (var document in MarkdownTree.Load(SiteData.ContentDirectory))
    {
        site.Static.MapPage(Page.Create<DocPage>(document.Path.Value, new Dictionary<string, object?> { ["Document"] = document }));
    }

    site.Static
        .MapPage<NotFound>()
        .MapFiles("/", SiteData.ContentDirectory, file => !MarkdownTree.IsMarkdownFile(file))
        .MapFiles("/", "assets");
}

return await site.RunAsync();
