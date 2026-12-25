using System.Reflection;

namespace VaultraMcp.Core.Common;

/// <summary>
/// Single runtime source of truth for the Vaultra MCP SemVer version, derived from
/// <c>Directory.Build.props</c> (and overridable via <c>-p:Version=...</c> during release builds).
/// </summary>
public static class VaultraVersion
{
    public const string FallbackVersion = "1.0.0";

    public static string Current { get; } = ResolveVersion(typeof(VaultraVersion).Assembly);

    internal static string ResolveVersion(Assembly assembly)
    {
        var infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            var normalized = NormalizeInformationalVersion(infoVersion);
            if (!string.IsNullOrEmpty(normalized))
            {
                return normalized;
            }
        }

        var assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is not null)
        {
            var patch = Math.Max(0, assemblyVersion.Build);
            return $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{patch}";
        }

        return FallbackVersion;
    }

    internal static string NormalizeInformationalVersion(string? rawVersion)
    {
        if (string.IsNullOrWhiteSpace(rawVersion))
        {
            return string.Empty;
        }

        var trimmed = rawVersion.Trim();
        var plusIdx = trimmed.IndexOf('+');
        if (plusIdx >= 0)
        {
            trimmed = trimmed[..plusIdx].Trim();
        }

        return trimmed;
    }
}
