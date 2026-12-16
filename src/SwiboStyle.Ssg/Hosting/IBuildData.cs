using System.Text.Json.Serialization.Metadata;

namespace SwiboStyle.Ssg;

/// <summary>
/// Data that a site collects when it is built, and that its pages rendered on request need too.
/// </summary>
/// <typeparam name="TSelf">The type that implements this interface.</typeparam>
/// <remarks>
/// <see cref="SsgApp.Data{T}"/> calls <see cref="Load"/> at build time only and writes the result to the site data file.
/// The rendering module reads the value back from that file, so what <see cref="Load"/> uses is not compiled into the module.
/// </remarks>
public interface IBuildData<TSelf>
    where TSelf : class, IBuildData<TSelf>
{
    /// <summary>How the data is written to and read from JSON.</summary>
    static abstract JsonTypeInfo<TSelf> JsonType { get; }

    /// <summary>Collects the data. Called at build time only, with the project directory as the current directory.</summary>
    static abstract TSelf Load();
}
