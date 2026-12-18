using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SwiboStyle.Ssg;

/// <summary>
/// The functions that the rendering module of a site exports to its host. Only bytes cross this boundary.
/// </summary>
/// <remarks>
/// The host reserves the memory for an input with <see cref="Allocate"/> and returns it with <see cref="Free"/>.
/// The memory of a result belongs to the module, and stays valid until the next call of any of these functions.
/// </remarks>
internal static unsafe class SwiboSsgEdgeExports
{
    private static byte* _result;
    private static int _resultLength;

    /// <summary>The runtime starts with the first exported call. The project is an executable, so it needs an entry point, which nothing calls.</summary>
    public static void Main()
    {
    }

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_allocate")]
    public static byte* Allocate(int length) => (byte*)NativeMemory.Alloc((nuint)length);

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_free")]
    public static void Free(byte* buffer) => NativeMemory.Free(buffer);

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_initialize")]
    public static int Initialize(byte* siteData, int length)
        => Report(EdgeHost.Initialize(new ReadOnlySpan<byte>(siteData, length), () => RunSiteProgram(null, [])));

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_render")]
    public static int Render(byte* request, int length) => Report(EdgeHost.Render(new ReadOnlySpan<byte>(request, length)));

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_submit")]
    public static int Submit(byte* request, int length) => Report(EdgeHost.Submit(new ReadOnlySpan<byte>(request, length)));

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_resume")]
    public static int Resume(byte* request, int length) => Report(EdgeHost.Resume(new ReadOnlySpan<byte>(request, length)));

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result")]
    public static byte* Result() => _result;

    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result_length")]
    public static int ResultLength() => _resultLength;

    /// <summary>
    /// The entry point of the site's program, as the compiler names it for top-level statements that end with <c>return await</c>.
    /// The site's assembly does not make it public, so it is reached by name.
    /// </summary>
    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "<Main>$")]
    private static extern Task<int> RunSiteProgram([UnsafeAccessorType(SwiboSsgSite.ProgramType)] object? program, string[] args);

    private static int Report(OnDemandResult result)
    {
        NativeMemory.Free(_result);
        _result = (byte*)NativeMemory.Alloc((nuint)result.Body.Length);
        result.Body.CopyTo(new Span<byte>(_result, result.Body.Length));
        _resultLength = result.Body.Length;
        return (int)result.Status;
    }
}
