namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// Something a form handler asks the host to do, because the rendering module cannot reach anything outside itself.
/// </summary>
/// <remarks>
/// A call is data. The handler describes it, the host performs it, and the handler continues with the <see cref="HostCallResult"/>.
/// Handlers usually make calls through <see cref="HostCalls"/>.
/// </remarks>
public abstract record HostCall
{
    private protected HostCall()
    {
    }

    /// <summary>Sends an HTTP <c>POST</c> request with form fields as its body.</summary>
    public static HostCall PostForm(HostText url, IEnumerable<KeyValuePair<string, HostText>> fields)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(fields);
        return new PostFormCall(url, fields.ToList());
    }

    /// <summary>Sends an HTTP <c>POST</c> request with JSON text as its body.</summary>
    public static HostCall PostJson(HostText url, string json)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(json);
        return new PostJsonCall(url, json);
    }

    /// <summary>Reads a note left by <see cref="Remember"/>. The result has the note as its body, or no body when there is none.</summary>
    public static HostCall Recall(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        return new RecallCall(key);
    }

    /// <summary>
    /// Leaves a note that <see cref="Recall"/> finds until it expires.
    /// The host keeps notes on a best-effort basis: a note can be lost early, and is not shared between all locations of the host.
    /// </summary>
    public static HostCall Remember(string key, string note, TimeSpan lifetime)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(note);
        ArgumentOutOfRangeException.ThrowIfLessThan(lifetime, TimeSpan.FromSeconds(1));
        return new RememberCall(key, note, (int)Math.Min(lifetime.TotalSeconds, int.MaxValue));
    }
}

internal sealed record PostFormCall(HostText Url, IReadOnlyList<KeyValuePair<string, HostText>> Fields) : HostCall;

internal sealed record PostJsonCall(HostText Url, string Json) : HostCall;

internal sealed record RecallCall(string Key) : HostCall;

internal sealed record RememberCall(string Key, string Note, int Seconds) : HostCall;
