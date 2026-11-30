using System.Reflection;

namespace TrainzLab.Engine;

/// <summary>Single source of the user-visible build label.
///
/// The package/build number is baked into the assembly at compile time from
/// <c>config/build-number.txt</c> (or an explicit <c>TrainsLabBuildNumber</c>
/// MSBuild property, which <c>tools/build/package.py</c> passes). Historical
/// release names remain immutable; every new executable and every acceptance
/// report identifies itself as <c>build-N</c> instead of a stale version tag.</summary>
internal static class GameBuild
{
    private const string MissingNumber = "unknown";

    private static readonly string Number = ReadBuildNumber();

    internal static string Label => "build-" + Number;

    internal static string Title => $"{ProductName} {Version} (build {Number})";

    /// <summary>build96 (user, 11 Nov 2026): the game is now called "Trainz Simulator HD 64". Saves, settings and
    /// the Android package identity keep their existing folders/ids.</summary>
    internal const string ProductName = "Trainz Simulator HD 64";

    internal static string EvidenceLabel => Label;

    /// <summary>Port version used by the main-menu version line.
    ///
    /// Deliberate adaptation: the original line reads
    /// <c>Trainz version 1.3.7 (build 57908)</c>. Build93 now has the explicitly
    /// requested port version0.9.3, retaining the original position/format and
    /// the authoritative sequential build number.</summary>
    internal static string Version => "0.9.8";

    /// <summary>The current sequential build number (for example "60").</summary>
    internal static string BuildNumber => Number;

    /// <summary>Original-format version/build label: <c>PRODUCT VERSION (build N)</c>.</summary>
    internal static string MenuVersionLine => $"{ProductName} {Version} (build {Number})";

    private static string ReadBuildNumber()
    {
        foreach (AssemblyMetadataAttribute attribute in typeof(GameBuild).Assembly
                     .GetCustomAttributes<AssemblyMetadataAttribute>())
            if (attribute.Key == "TrainsLabBuildNumber" &&
                !string.IsNullOrWhiteSpace(attribute.Value))
                return attribute.Value.Trim();
        return MissingNumber;
    }
}
