namespace SwiboStyle.Ssg.Cloudflare;

/// <summary>
/// One block of the <c>_headers</c> file: response headers added to the static files that a pattern matches.
/// </summary>
/// <param name="Pattern">The path or URL the headers apply to, such as <c>/images/*</c>.</param>
/// <param name="Headers">The names and values of the headers, in the order they are written.</param>
public sealed record CloudflareHeaderRule(string Pattern, IReadOnlyList<KeyValuePair<string, string>> Headers)
{
    /// <summary>Creates a rule that adds one header.</summary>
    public CloudflareHeaderRule(string pattern, string name, string value)
        : this(pattern, [new KeyValuePair<string, string>(name, value)])
    {
    }
}
