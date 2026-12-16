using System.Globalization;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Docs.Pages;

/// <summary>
/// Answers what is submitted with the form of <see cref="Form"/>.
/// </summary>
public static class FormHandler
{
    /// <summary>The longest name the form accepts, in characters.</summary>
    public const int NameLength = 20;

    /// <summary>The key of the note that says when the form was last submitted at this location.</summary>
    public const string LastSubmissionKey = "form-demo-last-submission";
    private static readonly TimeSpan LastSubmissionLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Greets whoever submitted a name, and says when the form was last submitted at this location.</summary>
    public static async Task<IResult> AnswerAsync(FormFields form, HostCalls host, EndpointContext context)
    {
        var name = form["name"].Trim();
        if (name.Length is 0 or > NameLength)
        {
            var error = name.Length == 0 ? "呼び名を入れてください。" : $"呼び名は {NameLength} 文字までにしてください。";
            return Show(new() { ["Name"] = name, ["Error"] = error });
        }

        var previous = ParseTime(await host.RecallAsync(LastSubmissionKey));
        await host.RememberAsync(LastSubmissionKey, context.Now.ToString("O", CultureInfo.InvariantCulture), LastSubmissionLifetime);
        return Show(new() { ["Greeting"] = new FormGreeting(name, previous) });
    }

    private static IResult Show(Dictionary<string, object?> parameters)
        => Results.Page(Page.Create<Form>(Form.PagePath, parameters));

    /// <summary>Reads the time of a submission from the note left under <see cref="LastSubmissionKey"/>.</summary>
    public static DateTimeOffset? ParseTime(string? text)
        => DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;
}
