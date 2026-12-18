using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// Reads the text written inside it as Markdown, and leaves the components and the elements with computed parts
/// that sit in that text as they are. A page written this way (by convention a <c>.md.razor</c> file) is Markdown
/// that can use the components of the project. The text inside those components is read as Markdown too.
/// </summary>
/// <remarks>
/// Razor compiles the file, so what Razor reads differently from Markdown has to be written its way:
/// <c>@@</c> for an at sign, and <c>&amp;lt;</c> for a less-than sign that starts no element.
/// </remarks>
public sealed class MarkdownContent : IComponent
{
    private const string ParagraphStart = "<p>";
    private const string ParagraphEnd = "</p>";

    private RenderHandle _handle;

    /// <summary>The Markdown text, with any components in it.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The notations to read in addition to Markdown. A value cascaded from an ancestor is used when omitted.</summary>
    [Parameter]
    public MarkdownOptions? Options { get; set; }

    /// <summary>The options given by an ancestor with <c>CascadingValue</c>, for a whole book or site.</summary>
    [CascadingParameter]
    public MarkdownOptions? CascadedOptions { get; set; }

    /// <inheritdoc />
    public void Attach(RenderHandle renderHandle) => _handle = renderHandle;

    /// <inheritdoc />
    public Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        var options = Options ?? CascadedOptions ?? MarkdownOptions.Default;
        _handle.Render(builder => Write(builder, ChildContent, options, frontMatterOf: null));
        return Task.CompletedTask;
    }

    // The frames of a render tree are read here, which the framework marks as not for application code (BL0006).
    // There is no other way to tell the text of a fragment from the components in it without compiling Markdown
    // before Razor, and the frame types read here have kept their shape since the first release of the framework.
#pragma warning disable BL0006
    /// <summary>Writes a fragment with its text read as Markdown.</summary>
    /// <param name="builder">Where to write.</param>
    /// <param name="content">The fragment: Markdown text, components, and elements with computed parts.</param>
    /// <param name="options">The notations to read in addition to Markdown.</param>
    /// <param name="frontMatterOf">The file whose text this is, when it may start with front matter, which is then left out.</param>
    internal static void Write(RenderTreeBuilder builder, RenderFragment? content, MarkdownOptions options, string? frontMatterOf)
    {
        if (content is null)
        {
            return;
        }

        using var scratch = new RenderTreeBuilder();
        content(scratch);
        var range = scratch.GetFrames();
        var frames = range.Array.AsSpan(0, range.Count);

        var marker = $"swibomd{Guid.NewGuid():N}x";
        var source = new StringBuilder();
        var held = new List<(int Start, int End)>();
        Collect(frames, 0, frames.Length, source, held, marker);

        var text = frontMatterOf is null ? source.ToString() : MarkdownMetadata.Split(frontMatterOf, source.ToString().TrimStart('\r', '\n')).Body;
        var html = MarkdownTree.ToHtml(Dedent(text), options);
        var sequence = 0;
        var position = 0;
        for (var index = 0; index < held.Count; index++)
        {
            var token = Token(marker, index);
            var found = html.IndexOf(token, position, StringComparison.Ordinal);
            if (found < 0)
            {
                throw new InvalidOperationException(
                    "A component or a computed value is written where Markdown does not keep text as it is, such as the address of a link. Move it out of there.");
            }

            var end = found + token.Length;
            var alone = frames[held[index].Start].FrameType != RenderTreeFrameType.Text
                && html.AsSpan(position, found - position).EndsWith(ParagraphStart, StringComparison.Ordinal)
                && html.AsSpan(end).StartsWith(ParagraphEnd, StringComparison.Ordinal);
            builder.AddMarkupContent(sequence++, alone ? html[position..(found - ParagraphStart.Length)] : html[position..found]);
            Replay(builder, frames, held[index].Start, held[index].End, ref sequence, options);
            position = alone ? end + ParagraphEnd.Length : end;
        }

        builder.AddMarkupContent(sequence, html[position..]);
    }

    /// <summary>Gathers the text of a fragment as Markdown, with a marker where something other than text sits.</summary>
    private static void Collect(ReadOnlySpan<RenderTreeFrame> frames, int start, int end, StringBuilder source, List<(int, int)> held, string marker)
    {
        for (var index = start; index < end;)
        {
            ref readonly var frame = ref frames[index];
            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Markup:
                    source.Append(frame.MarkupContent);
                    index++;
                    break;
                case RenderTreeFrameType.Region:
                    Collect(frames, index + 1, index + frame.RegionSubtreeLength, source, held, marker);
                    index += frame.RegionSubtreeLength;
                    break;
                default:
                    var length = Length(frame);
                    source.Append(Token(marker, held.Count));
                    held.Add((index, index + length));
                    index += length;
                    break;
            }
        }
    }

    /// <summary>Writes frames again as they were, except that the text inside components is read as Markdown.</summary>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2072",
        Justification = "The component type comes from a frame that the page's own compiled code made with OpenComponent<T>, which already keeps the type's members.")]
    private static void Replay(RenderTreeBuilder builder, ReadOnlySpan<RenderTreeFrame> frames, int start, int end, ref int sequence, MarkdownOptions options)
    {
        for (var index = start; index < end;)
        {
            ref readonly var frame = ref frames[index];
            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Element:
                    builder.OpenElement(sequence++, frame.ElementName);
                    Replay(builder, frames, index + 1, index + frame.ElementSubtreeLength, ref sequence, options);
                    builder.CloseElement();
                    index += frame.ElementSubtreeLength;
                    break;
                case RenderTreeFrameType.Component:
                    builder.OpenComponent(sequence++, frame.ComponentType);
                    for (var child = index + 1; child < index + frame.ComponentSubtreeLength; child++)
                    {
                        ref readonly var parameter = ref frames[child];
                        if (parameter.FrameType == RenderTreeFrameType.Attribute)
                        {
                            var value = parameter.AttributeValue is RenderFragment inner
                                ? (RenderFragment)(innerBuilder => Write(innerBuilder, inner, options, frontMatterOf: null))
                                : parameter.AttributeValue;
                            builder.AddComponentParameter(sequence++, parameter.AttributeName, value);
                        }
                    }

                    builder.CloseComponent();
                    index += frame.ComponentSubtreeLength;
                    break;
                case RenderTreeFrameType.Region:
                    builder.OpenRegion(sequence++);
                    Replay(builder, frames, index + 1, index + frame.RegionSubtreeLength, ref sequence, options);
                    builder.CloseRegion();
                    index += frame.RegionSubtreeLength;
                    break;
                case RenderTreeFrameType.Attribute:
                    builder.AddAttribute(sequence++, frame.AttributeName, frame.AttributeValue);
                    index++;
                    break;
                case RenderTreeFrameType.Text:
                    builder.AddContent(sequence++, frame.TextContent);
                    index++;
                    break;
                case RenderTreeFrameType.Markup:
                    builder.AddMarkupContent(sequence++, frame.MarkupContent);
                    index++;
                    break;
                default:
                    index++;
                    break;
            }
        }
    }

    private static int Length(in RenderTreeFrame frame) => frame.FrameType switch
    {
        RenderTreeFrameType.Element => frame.ElementSubtreeLength,
        RenderTreeFrameType.Component => frame.ComponentSubtreeLength,
        _ => 1,
    };
#pragma warning restore BL0006

    /// <summary>
    /// The text that stands for a component or a value while Markdown reads the rest. It is plain text between two
    /// private-use characters, so Markdown reads what is around it as usual, wherever in a line it sits.
    /// A component that is a paragraph of its own is taken out of the paragraph afterwards.
    /// </summary>
    private static string Token(string marker, int index) => $"\uE000{marker}{index}\uE001";

    /// <summary>
    /// Removes the indentation that every line shares, so that text indented to sit inside a component
    /// is not taken for an indented code block.
    /// </summary>
    private static string Dedent(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var shared = lines
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Length - line.TrimStart(' ').Length)
            .DefaultIfEmpty(0)
            .Min();
        return shared == 0
            ? string.Join('\n', lines)
            : string.Join('\n', lines.Select(line => string.IsNullOrWhiteSpace(line) ? "" : line[shared..]));
    }
}
