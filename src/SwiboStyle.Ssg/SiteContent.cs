using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace SwiboStyle.Ssg;

/// <summary>
/// The content of a generated output: either text or bytes.
/// </summary>
public sealed class SiteContent
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly byte[] _bytes;

    private SiteContent(byte[] bytes) => _bytes = bytes;

    /// <summary>Creates content from text, which is written as UTF-8 without a byte order mark.</summary>
    public static SiteContent FromText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new SiteContent(Utf8WithoutBom.GetBytes(text));
    }

    /// <summary>Creates content from bytes, which are written as they are.</summary>
    public static SiteContent FromBytes(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return new SiteContent(bytes);
    }

    /// <summary>Creates content from text, which is written as UTF-8 without a byte order mark.</summary>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator SiteContent?(string? text)
        => text is null ? null : FromText(text);

    /// <summary>Creates content from bytes, which are written as they are.</summary>
    [return: NotNullIfNotNull(nameof(bytes))]
    public static implicit operator SiteContent?(byte[]? bytes)
        => bytes is null ? null : FromBytes(bytes);

    /// <summary>The bytes that are written to the file.</summary>
    public ReadOnlyMemory<byte> ToBytes() => _bytes;
}
