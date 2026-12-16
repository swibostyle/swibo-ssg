namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What was sent with a <c>POST</c> request: either the text fields of a form, or JSON.
/// </summary>
public sealed class RequestBody
{
    private RequestBody(FormFields form, JsonBody? json)
    {
        Form = form;
        Json = json;
    }

    /// <summary>The submitted text fields. Empty when the body is JSON.</summary>
    public FormFields Form { get; }

    /// <summary>The submitted JSON, or <see langword="null"/> when the body is a form.</summary>
    public JsonBody? Json { get; }

    /// <summary>The body of a submitted form.</summary>
    public static RequestBody FromForm(FormFields form)
    {
        ArgumentNullException.ThrowIfNull(form);
        return new(form, null);
    }

    /// <summary>A body that was sent as JSON.</summary>
    public static RequestBody FromJson(string json) => new(FormFields.Empty, new JsonBody(json));
}
