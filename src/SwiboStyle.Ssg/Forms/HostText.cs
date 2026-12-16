namespace SwiboStyle.Ssg.Forms;

/// <summary>
/// A piece of text in a <see cref="HostCall"/> that is either written out, or filled in by the host.
/// </summary>
/// <remarks>
/// Text that the host fills in never enters the rendering module. A handler names a secret; it cannot read it.
/// </remarks>
public sealed record HostText
{
    private HostText(HostTextKind kind, string value)
    {
        Kind = kind;
        Value = value;
    }

    /// <summary>Where the text comes from.</summary>
    public HostTextKind Kind { get; }

    /// <summary>The text itself, or the name of the variable that holds it. Empty for the client address and the bearer token.</summary>
    public string Value { get; }

    /// <summary>
    /// The address of the client that sent the request, as the host sees it.
    /// A form field with this value is left out of the request when the host does not know the address.
    /// </summary>
    public static HostText ClientAddress { get; } = new(HostTextKind.ClientAddress, "");

    /// <summary>
    /// The token the client sent in its <c>Authorization</c> header with the <c>Bearer</c> scheme.
    /// It is empty when the request has no such header, and for pages and tasks, which answer no single client.
    /// </summary>
    public static HostText BearerToken { get; } = new(HostTextKind.BearerToken, "");

    /// <summary>Text that is used as written.</summary>
    public static HostText Literal(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new(HostTextKind.Literal, text);
    }

    /// <summary>The value of a variable or secret that is configured on the host.</summary>
    public static HostText Variable(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new(HostTextKind.Variable, name);
    }

    /// <summary>Uses a string as literal text.</summary>
    public static implicit operator HostText(string text) => Literal(text);
}

/// <summary>Where a <see cref="HostText"/> takes its text from.</summary>
public enum HostTextKind
{
    /// <summary>The text is written out in the call.</summary>
    Literal,

    /// <summary>The host fills in the value of a variable or secret.</summary>
    Variable,

    /// <summary>The host fills in the address of the client.</summary>
    ClientAddress,

    /// <summary>The host fills in the bearer token of the request.</summary>
    BearerToken,
}
