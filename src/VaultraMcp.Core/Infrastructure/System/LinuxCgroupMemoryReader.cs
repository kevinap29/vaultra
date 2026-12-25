using System.Globalization;
using System.Security;

namespace VaultraMcp.Core.Infrastructure.System;

/// <summary>
/// Reads the effective Linux cgroup v2 process memory limit by walking
/// <c>/proc/self/cgroup</c> upward through <c>/sys/fs/cgroup/.../memory.max</c>,
/// rejecting parent traversal segments (<c>..</c>), clamping positive limits to at least 1 MB,
/// and falling back safely to 350 MB on non-Linux or unconstrained hosts.
/// </summary>
public static class LinuxCgroupMemoryReader
{
    public const double DefaultProcessMemoryLimitMb = 350.0;

    public static double ResolveProcessMemoryLimitMb(double fallbackLimitMb = DefaultProcessMemoryLimitMb)
    {
        if (!OperatingSystem.IsLinux())
        {
            return fallbackLimitMb;
        }

        return ResolveProcessMemoryLimitMb(
            TryReadTextFile("/proc/self/cgroup"),
            TryReadTextFile,
            fallbackLimitMb);
    }

    public static double ResolveProcessMemoryLimitMb(
        string? procCgroupContent,
        Func<string, string?> readFile,
        double fallbackLimitMb = DefaultProcessMemoryLimitMb)
    {
        var cgroupRelPath = ExtractCgroupV2Path(procCgroupContent);
        if (cgroupRelPath is null)
        {
            return fallbackLimitMb;
        }

        var rawSegments = cgroupRelPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (rawSegments.Any(s => s == ".."))
        {
            return fallbackLimitMb;
        }

        var segments = rawSegments
            .Where(s => s != ".")
            .ToArray();

        long? minLimitBytes = null;
        for (var depth = segments.Length; depth >= 0; depth--)
        {
            var memoryMaxPath = depth == 0
                ? "/sys/fs/cgroup/memory.max"
                : $"/sys/fs/cgroup/{string.Join('/', segments.Take(depth))}/memory.max";

            var raw = readFile(memoryMaxPath)?.Trim();
            if (string.IsNullOrEmpty(raw) || string.Equals(raw, "max", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) && bytes > 0)
            {
                minLimitBytes = minLimitBytes.HasValue ? Math.Min(minLimitBytes.Value, bytes) : bytes;
            }
        }

        return minLimitBytes.HasValue
            ? Math.Max(1.0, Math.Round(minLimitBytes.Value / (1024.0 * 1024.0), 0, MidpointRounding.AwayFromZero))
            : fallbackLimitMb;
    }

    private static string? ExtractCgroupV2Path(string? procCgroupContent)
    {
        if (string.IsNullOrWhiteSpace(procCgroupContent))
        {
            return null;
        }

        foreach (var line in procCgroupContent.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("0::", StringComparison.Ordinal))
            {
                return trimmed[3..].Trim();
            }
        }

        return null;
    }

    private static string? TryReadTextFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
