using System.Runtime.InteropServices;

namespace SwiboStyle.Ssg.Docs.Edge;

/// <summary>
/// The functions the WebAssembly module exports to its host. Only bytes cross this boundary.
/// </summary>
/// <remarks>
/// The host allocates each input buffer with <see cref="Allocate"/> and frees it with <see cref="Free"/>.
/// The module owns the result buffer, which stays valid until the next call to
/// <see cref="Initialize"/>, <see cref="Render"/>, <see cref="Submit"/> or <see cref="Resume"/>.
/// </remarks>
public static unsafe class EdgeModule
{
    private static OnDemandModule? _module;
    private static PageRenderer? _renderer;
    private static byte* _result;
    private static int _resultLength;

    // The runtime is started by the first exported call, not by a program entry point,
    // but an executable project must still declare one.
    public static void Main()
    {
    }

    /// <summary>Allocates a buffer for the host to fill with input.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_allocate")]
    public static byte* Allocate(int length) => (byte*)NativeMemory.Alloc((nuint)length);

    /// <summary>Frees a buffer returned by <see cref="Allocate"/>.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_free")]
    public static void Free(byte* buffer) => NativeMemory.Free(buffer);

    /// <summary>Loads the site data, as UTF-8 JSON written at build time. Must be called once before the other entry points.</summary>
    /// <returns><c>0</c> on success, or <c>2</c> with the error message as the result.</returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_initialize")]
    public static int Initialize(byte* siteData, int length)
    {
        try
        {
            _renderer ??= new PageRenderer();
            _module = new OnDemandModule(new DocsSite(SiteData.FromJson(new ReadOnlySpan<byte>(siteData, length))), _renderer);
            return Report(new(OnDemandStatus.Rendered, []));
        }
        catch (Exception exception)
        {
            return Report(new(OnDemandStatus.Failed, System.Text.Encoding.UTF8.GetBytes(exception.ToString())));
        }
    }

    /// <summary>Renders the page for a request; see <see cref="OnDemandModule.Render"/>.</summary>
    /// <returns>The status as a number, with the body as the result.</returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_render")]
    public static int Render(byte* request, int length) => Report(Module.Render(new ReadOnlySpan<byte>(request, length)));

    /// <summary>Answers a form submission; see <see cref="OnDemandModule.Submit"/>.</summary>
    /// <returns>The status as a number, with the body as the result.</returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_submit")]
    public static int Submit(byte* request, int length) => Report(Module.Submit(new ReadOnlySpan<byte>(request, length)));

    /// <summary>Continues a form submission with the result of the host call it waits for; see <see cref="OnDemandModule.Resume"/>.</summary>
    /// <returns>The status as a number, with the body as the result.</returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_resume")]
    public static int Resume(byte* request, int length) => Report(Module.Resume(new ReadOnlySpan<byte>(request, length)));

    /// <summary>The address of the result of the last call.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result")]
    public static byte* Result() => _result;

    /// <summary>The length in bytes of the result of the last call.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result_length")]
    public static int ResultLength() => _resultLength;

    private static OnDemandModule Module
        => _module ?? throw new InvalidOperationException("The module has not been initialized with site data.");

    private static int Report(OnDemandResult result)
    {
        NativeMemory.Free(_result);
        _result = (byte*)NativeMemory.Alloc((nuint)result.Body.Length);
        result.Body.CopyTo(new Span<byte>(_result, result.Body.Length));
        _resultLength = result.Body.Length;
        return (int)result.Status;
    }
}
