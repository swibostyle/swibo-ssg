namespace SwiboStyle.Ssg.TextImages;

/// <summary>What <see cref="SkiaTextImages"/> draws, and with which fonts.</summary>
public sealed record SkiaTextImageOptions
{
    /// <summary>
    /// The font file that emoji are drawn with, such as a color emoji font. Emoji are left as text when omitted.
    /// </summary>
    public string? EmojiFont { get; init; }

    /// <summary>
    /// The font file of the body text, which kana with a voiced mark are drawn with (<c>あ゛</c>, where no single
    /// code point stands for the pair). Such pairs are left as text when omitted.
    /// </summary>
    public string? TextFont { get; init; }

    /// <summary>
    /// Whether a voiced mark typed as a character of its own (<c>゛</c> U+309B, <c>゜</c> U+309C) is drawn onto the
    /// letter before it, as the combining marks (U+3099, U+309A) are.
    /// </summary>
    public bool SpacingVoicedMarks { get; init; } = true;

    /// <summary>The height in pixels that one em of text is drawn at.</summary>
    public int PixelsPerEm { get; init; } = 128;

    /// <summary>Whether images are drawn in shades of gray, for a book that is printed without color.</summary>
    public bool Grayscale { get; init; }

    /// <summary>The class of the image of an emoji. The image is a square cropped to what is drawn.</summary>
    public string EmojiClass { get; init; } = "emoji";

    /// <summary>
    /// The class of the image of a kana with a voiced mark. The image is the em box of the letter:
    /// one em wide and high, with the baseline 0.12 em above its bottom edge.
    /// </summary>
    public string VoicedClass { get; init; } = "voiced-kana";
}
