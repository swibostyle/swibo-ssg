using System.Reflection;

namespace SwiboStyle.Ssg;

/// <summary>
/// Reads the build configuration a project was built with (<c>dotnet run -c Epub</c>), so that one project
/// can make a different thing for each configuration.
/// </summary>
public static class BuildConfiguration
{
    /// <summary>
    /// The name of the configuration <paramref name="assembly"/> was built with, such as <c>Debug</c> or one the project
    /// names itself, or <see langword="null"/> when the assembly does not record it. The .NET SDK records it by default.
    /// </summary>
    /// <param name="assembly">The assembly of the project. The entry assembly when omitted.</param>
    public static string? Of(Assembly? assembly = null)
        => (assembly ?? Assembly.GetEntryAssembly())?.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration;
}
