using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Creates the answers of an endpoint.
/// </summary>
/// <remarks>
/// The methods that have a counterpart in ASP.NET Core behave like it. Those that would need reflection there,
/// such as writing an object as JSON without naming its type information, do not exist here.
/// No answer is ever stored by the host or by browsers.
/// </remarks>
public static class Results
{
    private const string TextContentType = "text/plain; charset=utf-8";
    private const string JsonContentType = "application/json; charset=utf-8";

    /// <summary>Answers with a page, rendered like every other page of the site, with status 200.</summary>
    public static IResult Page(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new PageResult(page);
    }

    /// <summary>Answers like a path that has no page: with the site's "not found" page and status 404.</summary>
    public static IResult NotFound() => new NotFoundResult();

    /// <summary>
    /// Sends the browser to another URL: with status 302, or 301 when <paramref name="permanent"/>.
    /// Browsers follow both with a <c>GET</c> request. With <paramref name="preserveMethod"/> the status is 307 or 308,
    /// and the browser repeats the submission at the new URL.
    /// </summary>
    public static IResult Redirect(string url, bool permanent = false, bool preserveMethod = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(url);
        var status = (permanent, preserveMethod) switch
        {
            (false, false) => 302,
            (true, false) => 301,
            (false, true) => 307,
            (true, true) => 308,
        };
        return new ResponseResult(status, null, url, null);
    }

    /// <summary>Answers with text. The content type is <c>text/plain; charset=utf-8</c> unless another is given.</summary>
    public static IResult Text(string content, string? contentType = null, int? statusCode = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        return new ResponseResult(CheckStatus(statusCode ?? 200), contentType ?? TextContentType, null, content);
    }

    /// <summary>Answers with a value written as JSON, using type information generated at build time.</summary>
    public static IResult Json<TValue>(TValue value, JsonTypeInfo<TValue> jsonTypeInfo, string? contentType = null, int? statusCode = null)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        return new ResponseResult(CheckStatus(statusCode ?? 200), contentType ?? JsonContentType, null, JsonSerializer.Serialize(value, jsonTypeInfo));
    }

    /// <summary>Answers with a status and no body.</summary>
    public static IResult StatusCode(int statusCode) => new ResponseResult(CheckStatus(statusCode), null, null, null);

    private static int CheckStatus(int statusCode)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(statusCode, 200);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(statusCode, 599);
        return statusCode;
    }
}

/// <summary>An answer that is a page of the site.</summary>
/// <param name="Page">The page to render.</param>
public sealed record PageResult(Page Page) : IResult;

/// <summary>An answer like that of a path that has no page.</summary>
public sealed record NotFoundResult : IResult;

/// <summary>An answer that is not a page: a redirect, text, JSON or a bare status.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="ContentType">The content type of the body, if any.</param>
/// <param name="Location">The URL the browser is sent to, if any.</param>
/// <param name="Body">The text of the body, if any.</param>
public sealed record ResponseResult(int Status, string? ContentType, string? Location, string? Body) : IResult;
