using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace SwiboStyle.Ssg.Tests;

public sealed class Greeting : ComponentBase, IDisposable
{
    public static int DisposedCount;

    public void Dispose() => Interlocked.Increment(ref DisposedCount);

    [Parameter]
    public string Name { get; set; } = "";

    private string? _loaded;

    protected override async Task OnInitializedAsync()
    {
        await Task.Yield();
        _loaded = "loaded";
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "p");
        builder.AddAttribute(1, "data-state", _loaded);
        builder.AddContent(2, Name);
        builder.CloseElement();
    }
}
