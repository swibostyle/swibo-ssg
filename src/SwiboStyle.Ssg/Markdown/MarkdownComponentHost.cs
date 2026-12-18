using Microsoft.AspNetCore.Components;

namespace SwiboStyle.Ssg.Markdown;

/// <summary>
/// Renders a component written in a <c>.md.razor</c> file, reading its text as Markdown.
/// The part of the component that the build writes hands its rendering to this class; it is not used by hand.
/// </summary>
/// <param name="renderHandle">The handle the renderer attached the component with.</param>
/// <param name="sourceFile">The file the component is written in, for messages.</param>
public sealed class MarkdownComponentHost(RenderHandle renderHandle, string sourceFile)
{
    private bool _initialized;

    /// <summary>Runs the component's lifecycle methods, as its base class would, and renders it.</summary>
    /// <param name="content">The component's own rendering: its text, and the components in it.</param>
    /// <param name="options">The notations to read in addition to Markdown, usually cascaded from the page's layout.</param>
    /// <param name="onInitialized">The component's <c>OnInitialized</c>.</param>
    /// <param name="onInitializedAsync">The component's <c>OnInitializedAsync</c>.</param>
    /// <param name="onParametersSet">The component's <c>OnParametersSet</c>.</param>
    /// <param name="onParametersSetAsync">The component's <c>OnParametersSetAsync</c>.</param>
    public async Task RenderAsync(
        RenderFragment content,
        MarkdownOptions? options,
        Action onInitialized,
        Func<Task> onInitializedAsync,
        Action onParametersSet,
        Func<Task> onParametersSetAsync)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(onInitialized);
        ArgumentNullException.ThrowIfNull(onInitializedAsync);
        ArgumentNullException.ThrowIfNull(onParametersSet);
        ArgumentNullException.ThrowIfNull(onParametersSetAsync);

        if (!_initialized)
        {
            _initialized = true;
            onInitialized();
            await onInitializedAsync();
        }

        onParametersSet();
        await onParametersSetAsync();
        renderHandle.Render(builder => MarkdownContent.Write(builder, content, options ?? MarkdownOptions.Default, sourceFile));
    }
}
