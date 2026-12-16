namespace SwiboStyle.Ssg.Cloudflare;

/// <summary>
/// One line of the <c>_redirects</c> file: requests for a path are answered with a redirect to another.
/// </summary>
/// <param name="From">
/// The path that is redirected, such as <c>/old/</c>. It may have one <c>*</c>, which matches the rest of the path,
/// and placeholders such as <c>:year</c>, each of which matches one segment.
/// </param>
/// <param name="To">The path or URL to redirect to. <c>:splat</c> stands for what <c>*</c> matched, and a placeholder for what it matched.</param>
/// <param name="Status">The status code of the redirect: 301, 302, 303, 307 or 308.</param>
public sealed record CloudflareRedirect(string From, string To, int Status = 301);
