using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SwiboStyle.Ssg.Docs.Edge;

/// <summary>
/// The functions the WebAssembly module exports to its host. Only bytes cross this boundary.
/// </summary>
/// <remarks>
/// The host allocates each input buffer with <see cref="Allocate"/> and frees it with <see cref="Free"/>.
/// The module owns the result buffer, which stays valid until the next call to
/// <see cref="Initialize"/> or <see cref="Render"/>.
/// </remarks>
public static unsafe class EdgeModule
{
    private const int Rendered = 0;
    private const int NoSuchPage = 1;
    private const int Failed = 2;

    private static DocsSite? _site;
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

    /// <summary>Loads the site data, as UTF-8 JSON written at build time. Must be called once before <see cref="Render"/>.</summary>
    /// <returns><c>0</c> on success, or <c>2</c> with the error message as the result.</returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_initialize")]
    public static int Initialize(byte* siteData, int length)
    {
        try
        {
            _site = new DocsSite(SiteData.FromJson(new ReadOnlySpan<byte>(siteData, length)));
            _renderer ??= new PageRenderer();
            SetResult([]);
            return Rendered;
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <summary>Renders the page for a request given as UTF-8 JSON with the members <c>path</c> and <c>now</c>.</summary>
    /// <returns>
    /// <c>0</c> with the HTML as the result, <c>1</c> when the site has no such page,
    /// or <c>2</c> with the error message as the result.
    /// </returns>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_render")]
    public static int Render(byte* request, int length)
    {
        try
        {
            if (_site is null || _renderer is null)
            {
                return Fail("The module has not been initialized with site data.");
            }

            var parsed = JsonSerializer.Deserialize(new ReadOnlySpan<byte>(request, length), EdgeJsonContext.Default.EdgeRequest);
            if (parsed is not { Path: not null })
            {
                return Fail("The request has no path.");
            }

            if (_site.Resolve(new OnDemandRequest(parsed.Path, parsed.Now)) is not { } page)
            {
                SetResult([]);
                return NoSuchPage;
            }

            // The module has no thread pool that could finish a render which is waiting for something.
            var render = _renderer.RenderAsync(page);
            if (!render.IsCompleted)
            {
                return Fail($"Rendering '{parsed.Path}' did not complete synchronously.");
            }

            SetResult(Encoding.UTF8.GetBytes(render.GetAwaiter().GetResult()));
            return Rendered;
        }
        catch (Exception exception)
        {
            return Fail(exception.ToString());
        }
    }

    /// <summary>The address of the result of the last call.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result")]
    public static byte* Result() => _result;

    /// <summary>The length in bytes of the result of the last call.</summary>
    [UnmanagedCallersOnly(EntryPoint = "swibo_ssg_result_length")]
    public static int ResultLength() => _resultLength;

    private static int Fail(string message)
    {
        SetResult(Encoding.UTF8.GetBytes(message));
        return Failed;
    }

    private static void SetResult(ReadOnlySpan<byte> bytes)
    {
        NativeMemory.Free(_result);
        _result = (byte*)NativeMemory.Alloc((nuint)bytes.Length);
        bytes.CopyTo(new Span<byte>(_result, bytes.Length));
        _resultLength = bytes.Length;
    }
}

/// <summary>A request as the host sends it.</summary>
/// <param name="Path">The requested site path.</param>
/// <param name="Now">The time of the request.</param>
internal sealed record EdgeRequest(string? Path, DateTimeOffset Now);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EdgeRequest))]
internal sealed partial class EdgeJsonContext : JsonSerializerContext;
