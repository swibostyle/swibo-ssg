using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using SwiboStyle.Ssg.Forms;

namespace SwiboStyle.Ssg.Docs.Pages;

/// <summary>
/// Answers what is submitted with the form of <see cref="Form"/>.
/// </summary>
[Route(Form.PagePath)]
public sealed class FormHandler
{
    /// <summary>The key of the note that says when the form was last submitted at this location.</summary>
    public const string LastSubmissionKey = "form-demo-last-submission";

    private static readonly TimeSpan LastSubmissionLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Greets whoever submitted a name, and says when the form was last submitted at this location.</summary>
    public async Task<IResult> OnPostAsync(FormFields form, HostCalls host, EndpointContext context)
    {
        var input = form.Bind<FormInput>();
        if (!input.IsValid)
        {
            return Show(new() { ["Name"] = input.Value.Name, ["Error"] = input.ErrorFor(nameof(FormInput.Name)) });
        }

        var previous = ParseTime(await host.RecallAsync(LastSubmissionKey));
        await host.RememberAsync(LastSubmissionKey, context.Now.ToString("O", CultureInfo.InvariantCulture), LastSubmissionLifetime);
        return Show(new() { ["Greeting"] = new FormGreeting(input.Value.Name.Trim(), previous) });
    }

    /// <summary>Reads the time of a submission from the note left under <see cref="LastSubmissionKey"/>.</summary>
    public static DateTimeOffset? ParseTime(string? text)
        => DateTimeOffset.TryParseExact(text, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time) ? time : null;

    private static IResult Show(Dictionary<string, object?> parameters)
        => Results.Page(Page.Create<Form>(Form.PagePath, parameters));
}

/// <summary>
/// What the form of <see cref="Form"/> sends.
/// </summary>
public sealed class FormInput
{
    /// <summary>The longest name the form accepts, in characters.</summary>
    public const int NameLength = 20;

    /// <summary>What to call whoever submitted the form.</summary>
    [Required(ErrorMessage = "呼び名を入れてください。")]
    [StringLength(NameLength, ErrorMessage = "呼び名は {1} 文字までにしてください。")]
    public string Name { get; set; } = "";
}
