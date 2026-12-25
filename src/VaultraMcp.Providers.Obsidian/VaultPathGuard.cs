namespace VaultraMcp.Providers.Obsidian;

/// <summary>
/// Strict path canonicalization and traversal guard for Obsidian Primary Store (Mode A)
/// and One-Way Mirror (Mode B). Rejects <c>..</c>, absolute/UNC escapes, and null bytes.
/// </summary>
public static class VaultPathGuard
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string CanonicalizeRoot(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || rootPath.Contains('\0'))
        {
            throw new ArgumentException("Vault or mirror root path is required and must not contain null characters.", nameof(rootPath));
        }

        return Path.GetFullPath(rootPath.Trim())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    public static string ResolveSafeChildPath(string canonicalRoot, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains('\0'))
        {
            throw new UnauthorizedAccessException("Relative path is empty or contains invalid characters.");
        }

        var normalizedInput = relativePath.Trim();
        if (Path.IsPathRooted(normalizedInput) ||
            normalizedInput.StartsWith(@"\\", StringComparison.Ordinal) ||
            normalizedInput.StartsWith("//", StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("Absolute or UNC paths are not permitted inside the vault.");
        }

        var segments = normalizedInput.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            if (segment == ".." || segment.Contains('\0'))
            {
                throw new UnauthorizedAccessException("Path traversal ('..') is not permitted inside the vault.");
            }
        }

        var combined = Path.GetFullPath(Path.Combine(canonicalRoot, normalizedInput));
        EnsurePathWithinRoot(canonicalRoot, combined, allowExactRoot: false);
        return combined;
    }

    public static string ResolveSafeSubdirectory(string canonicalRoot, string? subfolder)
    {
        if (string.IsNullOrWhiteSpace(subfolder) || subfolder.Trim() is "." or "/" or "\\")
        {
            return canonicalRoot;
        }

        return ResolveSafeChildPath(canonicalRoot, subfolder);
    }

    public static void EnsurePathWithinRoot(string canonicalRoot, string candidateFullPath, bool allowExactRoot = false)
    {
        var fullCandidate = Path.GetFullPath(candidateFullPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (allowExactRoot && string.Equals(fullCandidate, canonicalRoot, PathComparison))
        {
            return;
        }

        var rootWithSep = canonicalRoot + Path.DirectorySeparatorChar;
        if (!fullCandidate.StartsWith(rootWithSep, PathComparison))
        {
            throw new UnauthorizedAccessException("Resolved path escapes the configured vault root.");
        }
    }

    public static string ToRelativeForwardSlashPath(string canonicalRoot, string fullFilePath)
    {
        EnsurePathWithinRoot(canonicalRoot, fullFilePath, allowExactRoot: false);
        var rel = Path.GetRelativePath(canonicalRoot, Path.GetFullPath(fullFilePath));
        return rel.Replace('\\', '/');
    }

    public static string SanitizeNamespaceSegment(string namespaceName)
    {
        if (string.IsNullOrWhiteSpace(namespaceName) || namespaceName.Contains('\0'))
        {
            throw new UnauthorizedAccessException("Namespace name is invalid.");
        }

        var trimmed = namespaceName.Trim();
        if (trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.Contains('/') ||
            trimmed.Contains('\\') ||
            trimmed.Contains(':'))
        {
            throw new UnauthorizedAccessException("Namespace name contains forbidden path characters.");
        }

        return trimmed;
    }

    public static bool IsInsideHiddenDirectory(string relativeForwardSlashPath)
    {
        var parts = relativeForwardSlashPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i].StartsWith('.'))
            {
                return true;
            }
        }

        return parts.Length > 0 && parts[^1].StartsWith('.');
    }
}
