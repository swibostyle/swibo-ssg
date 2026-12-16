namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// What a form handler answers: the page to show, or a host call to wait for before deciding.
/// </summary>
/// <remarks>
/// <para>
/// The rendering module cannot pause a handler while the host works. Instead, the handler is run again from the start
/// each time a host call has finished, and the results so far are fed back to it in order.
/// A handler must therefore decide from the submission and those results alone, and do nothing else that can be observed.
/// </para>
/// </remarks>
public abstract record FormResponse
{
    private protected FormResponse()
    {
    }

    /// <summary>Answers the submission with a page. The page is never stored.</summary>
    public static FormResponse Show(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return new ShowPage(page);
    }

    /// <summary>Asks the host to perform a call, and continues with its result.</summary>
    public static FormResponse After(HostCall call, Func<HostCallResult, FormResponse> then)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(then);
        return new AwaitHostCall(call, then);
    }
}

internal sealed record ShowPage(Page Page) : FormResponse;

internal sealed record AwaitHostCall(HostCall Call, Func<HostCallResult, FormResponse> Then) : FormResponse;
