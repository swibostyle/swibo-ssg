using System.Globalization;
using System.Text;

namespace SwiboStyle.Ssg.Cloudflare;

/// <summary>
/// Writes the files that tell Cloudflare Workers how to serve the static files of a site.
/// </summary>
public static class CloudflareFiles
{
    /// <summary>The path of the file that lists redirects.</summary>
    public const string RedirectsPath = "/_redirects";

    /// <summary>The path of the file that lists response headers.</summary>
    public const string HeadersPath = "/_headers";

    private const int MaxRedirectLineLength = 1000;
    private const int MaxHeaderLineLength = 2000;
    private const int MaxHeaderRules = 100;
    private const int MaxStaticRedirects = 2000;
    private const int MaxDynamicRedirects = 100;

    private static readonly int[] RedirectStatuses = [301, 302, 303, 307, 308];

    /// <summary>Writes the content of the <c>_redirects</c> file. The first redirect that matches a request is the one applied.</summary>
    /// <exception cref="ArgumentException">
    /// A redirect could not be written as one line that the platform reads, or there are more redirects than it accepts.
    /// </exception>
    public static string Redirects(IEnumerable<CloudflareRedirect> redirects)
    {
        ArgumentNullException.ThrowIfNull(redirects);
        var file = new StringBuilder();
        var staticCount = 0;
        var dynamicCount = 0;
        foreach (var redirect in redirects)
        {
            RequireToken(redirect.From, nameof(redirects));
            RequireToken(redirect.To, nameof(redirects));
            if (!redirect.From.StartsWith('/'))
            {
                throw new ArgumentException($"A redirect must start from a path: '{redirect.From}'.", nameof(redirects));
            }

            if (!RedirectStatuses.Contains(redirect.Status))
            {
                throw new ArgumentException($"A redirect cannot have the status {redirect.Status}: '{redirect.From}'.", nameof(redirects));
            }

            var line = string.Create(CultureInfo.InvariantCulture, $"{redirect.From} {redirect.To} {redirect.Status}");
            if (line.Length > MaxRedirectLineLength)
            {
                throw new ArgumentException($"A redirect is longer than {MaxRedirectLineLength} characters: '{redirect.From}'.", nameof(redirects));
            }

            if (redirect.From.Contains('*') || redirect.From.Contains("/:", StringComparison.Ordinal))
            {
                dynamicCount++;
            }
            else
            {
                staticCount++;
            }

            file.Append(line).Append('\n');
        }

        if (staticCount > MaxStaticRedirects || dynamicCount > MaxDynamicRedirects)
        {
            throw new ArgumentException(
                $"There are {staticCount} redirects without and {dynamicCount} with a wildcard or placeholder; the limits are {MaxStaticRedirects} and {MaxDynamicRedirects}.",
                nameof(redirects));
        }

        return file.ToString();
    }

    /// <summary>Writes the content of the <c>_headers</c> file. Rules are applied in the order they are given.</summary>
    /// <exception cref="ArgumentException">
    /// A rule could not be written as lines that the platform reads, or there are more rules than it accepts.
    /// </exception>
    public static string Headers(IEnumerable<CloudflareHeaderRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var file = new StringBuilder();
        var count = 0;
        foreach (var rule in rules)
        {
            RequireToken(rule.Pattern, nameof(rules));
            if (rule.Headers.Count == 0)
            {
                throw new ArgumentException($"A header rule has no headers: '{rule.Pattern}'.", nameof(rules));
            }

            if (++count > MaxHeaderRules)
            {
                throw new ArgumentException($"There are more than {MaxHeaderRules} header rules.", nameof(rules));
            }

            AppendHeaderLine(file, rule.Pattern, nameof(rules));
            foreach (var (name, value) in rule.Headers)
            {
                if (name.Length == 0 || name.Any(character => character == ':' || char.IsWhiteSpace(character) || char.IsControl(character))
                    || value.Any(char.IsControl) || value != value.Trim())
                {
                    throw new ArgumentException($"A header cannot be written on one line: '{name}' for '{rule.Pattern}'.", nameof(rules));
                }

                AppendHeaderLine(file, $"  {name}: {value}", nameof(rules));
            }
        }

        return file.ToString();
    }

    private static void AppendHeaderLine(StringBuilder file, string line, string parameterName)
    {
        if (line.Length > MaxHeaderLineLength)
        {
            throw new ArgumentException($"A line of the headers file is longer than {MaxHeaderLineLength} characters: '{line[..40]}…'.", parameterName);
        }

        file.Append(line).Append('\n');
    }

    private static void RequireToken(string text, string parameterName)
    {
        if (text.Length == 0 || text.StartsWith('#') || text.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
        {
            throw new ArgumentException($"A path or URL must be non-empty, without spaces, and must not start with '#': '{text}'.", parameterName);
        }
    }
}
