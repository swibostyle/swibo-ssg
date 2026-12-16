namespace SwiboStyle.Ssg.Cloudflare;

/// <summary>
/// Maps the files that tell Cloudflare Workers how to serve the static files of a site.
/// </summary>
public static class CloudflareSiteExtensions
{
    /// <summary>Maps the <c>_redirects</c> file. The first redirect that matches a request is the one applied.</summary>
    /// <exception cref="ArgumentException">
    /// A redirect could not be written as one line that the platform reads, or there are more redirects than it accepts.
    /// </exception>
    public static StaticSite MapCloudflareRedirects(this StaticSite site, IEnumerable<CloudflareRedirect> redirects)
    {
        ArgumentNullException.ThrowIfNull(site);
        var file = CloudflareFiles.Redirects(redirects);
        return site.Map(CloudflareFiles.RedirectsPath, _ => SiteContent.FromText(file));
    }

    /// <summary>Maps the <c>_headers</c> file. Rules are applied in the order they are given.</summary>
    /// <exception cref="ArgumentException">
    /// A rule could not be written as lines that the platform reads, or there are more rules than it accepts.
    /// </exception>
    public static StaticSite MapCloudflareHeaders(this StaticSite site, IEnumerable<CloudflareHeaderRule> rules)
    {
        ArgumentNullException.ThrowIfNull(site);
        var file = CloudflareFiles.Headers(rules);
        return site.Map(CloudflareFiles.HeadersPath, _ => SiteContent.FromText(file));
    }
}
