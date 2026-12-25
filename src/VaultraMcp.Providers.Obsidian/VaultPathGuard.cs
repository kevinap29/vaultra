namespace VaultraMcp.Providers.Obsidian;

/// <summary>
/// Strict path canonicalization, traversal guard, and symlink/reparse-point barrier
/// for Obsidian Primary Store (Mode A) and One-Way Mirror (Mode B).
/// Rejects <c>..</c>, absolute/UNC escapes, null bytes, and reparse points inside the vault root.
/// </summary>
public static class VaultPathGuard
{
    public const long MaxMarkdownFileBytes = 2 * 1024 * 1024; // 2 MiB

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string CanonicalizeRoot(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || rootPath.Contains('\0'))
        {
            throw new ArgumentException("Vault or mirror root path is required and must not contain null characters.", nameof(rootPath));
        }

        var full = Path.GetFullPath(rootPath.Trim());
        var resolved = ResolveRealPathPrefix(full);
        return TrimTrailingSeparators(resolved);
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
        EnsureNoSymlinkEscape(canonicalRoot, combined, allowExactRoot: false);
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
        var normalizedRoot = TrimTrailingSeparators(canonicalRoot);
        var fullCandidate = TrimTrailingSeparators(Path.GetFullPath(candidateFullPath));

        if (allowExactRoot && string.Equals(fullCandidate, normalizedRoot, PathComparison))
        {
            return;
        }

        var rootWithSep = normalizedRoot.EndsWith(Path.DirectorySeparatorChar)
            ? normalizedRoot
            : normalizedRoot + Path.DirectorySeparatorChar;
        if (!fullCandidate.StartsWith(rootWithSep, PathComparison))
        {
            throw new UnauthorizedAccessException("Resolved path escapes the configured vault root.");
        }
    }

    /// <summary>
    /// Verifies <paramref name="candidateFullPath"/> stays within <paramref name="canonicalRoot"/>
    /// and that no existing filesystem segment strictly below <paramref name="canonicalRoot"/>
    /// down to <paramref name="candidateFullPath"/> is a symlink, junction, or reparse point.
    /// </summary>
    public static void EnsureNoSymlinkEscape(string canonicalRoot, string candidateFullPath, bool allowExactRoot = false)
    {
        EnsurePathWithinRoot(canonicalRoot, candidateFullPath, allowExactRoot);

        var normalizedRoot = TrimTrailingSeparators(canonicalRoot);
        var fullCandidate = TrimTrailingSeparators(Path.GetFullPath(candidateFullPath));

        if (string.Equals(fullCandidate, normalizedRoot, PathComparison))
        {
            return;
        }

        var relative = Path.GetRelativePath(normalizedRoot, fullCandidate);
        var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        var current = normalizedRoot;
        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);
            if (IsReparsePoint(current))
            {
                throw new InvalidOperationException("Symlinks and reparse points are not permitted inside the configured vault root.");
            }
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="path"/> exists as a symlink, junction,
    /// or other filesystem reparse point (fail-closed on inaccessible entries).
    /// Returns <see langword="false"/> if the path does not exist or is a normal file/directory.
    /// </summary>
    public static bool IsReparsePoint(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }

            FileSystemInfo info = (attributes & FileAttributes.Directory) != 0
                ? new DirectoryInfo(path)
                : new FileInfo(path);
            return info.LinkTarget is not null;
        }
        catch (FileNotFoundException)
        {
            try
            {
                return new FileInfo(path).LinkTarget is not null;
            }
            catch
            {
                return false;
            }
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch (IOException)
        {
            // Fail-closed if attributes cannot be read on an existing/broken reparse entry.
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // Fail-closed on inaccessible entries inside vault.
            return true;
        }
    }

    private static string ResolveRealPathPrefix(string fullPath)
    {
        var pathRoot = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(pathRoot))
        {
            return fullPath;
        }

        var remainder = fullPath[pathRoot.Length..];
        if (string.IsNullOrEmpty(remainder))
        {
            return pathRoot;
        }

        var segments = remainder.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var current = pathRoot;
        var prefixMissing = false;

        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);
            if (prefixMissing)
            {
                continue;
            }

            try
            {
                if (Directory.Exists(current) || File.Exists(current) || HasReparseAttribute(current))
                {
                    var target = Directory.ResolveLinkTarget(current, returnFinalTarget: true);
                    if (target is not null)
                    {
                        var resolvedTarget = target.FullName;
                        if (OperatingSystem.IsWindows() &&
                            resolvedTarget.StartsWith(@"\\?\", StringComparison.Ordinal) &&
                            resolvedTarget.Length >= 6 &&
                            resolvedTarget[5] == ':')
                        {
                            resolvedTarget = resolvedTarget[4..];
                        }

                        current = Path.GetFullPath(resolvedTarget);
                    }
                }
                else
                {
                    prefixMissing = true;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }

        return Path.GetFullPath(current);
    }

    private static bool HasReparseAttribute(string path)
    {
        try
        {
            var attrs = File.GetAttributes(path);
            return (attrs & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string TrimTrailingSeparators(string path)
    {
        var root = Path.GetPathRoot(path);
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrEmpty(trimmed) && !string.IsNullOrEmpty(root))
        {
            return root;
        }

        if (OperatingSystem.IsWindows() &&
            trimmed.Length == 2 &&
            trimmed[1] == ':' &&
            !string.IsNullOrEmpty(root))
        {
            return root;
        }

        return trimmed;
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
