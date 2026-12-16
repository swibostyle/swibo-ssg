using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SwiboStyle.Ssg.Docs.Pages;
using SwiboStyle.Ssg.Markdown;

namespace SwiboStyle.Ssg.Docs;

/// <summary>
/// What pages rendered on request need to know about the rest of the site.
/// Collected at build time and handed to the on-demand host, which has no access to the content files.
/// </summary>
/// <param name="Navigation">The document list shown on every page.</param>
public sealed record SiteData(IReadOnlyList<NavigationEntry> Navigation) : IBuildData<SiteData>
{
    /// <summary>The directory of the documents, from the project directory.</summary>
    public const string ContentDirectory = "../docs";

    /// <inheritdoc />
    public static JsonTypeInfo<SiteData> JsonType => SiteDataJsonContext.Default.SiteData;

    /// <inheritdoc />
    public static SiteData Load() => From(MarkdownTree.Load(ContentDirectory));

    /// <summary>Builds the site data from the documents, adding the pages that have no document.</summary>
    public static SiteData From(IEnumerable<MarkdownDocument> documents)
        => new(NavigationEntry.From(documents)
            .Append(new NavigationEntry(OnDemand.PagePath, OnDemand.PageTitle, 1))
            .Append(new NavigationEntry(Form.PagePath, Form.PageTitle, 1))
            .ToList());
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SiteData))]
internal sealed partial class SiteDataJsonContext : JsonSerializerContext;
