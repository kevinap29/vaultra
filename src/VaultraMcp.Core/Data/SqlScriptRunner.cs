using System.Data;
using System.Reflection;
using Microsoft.Data.Sqlite;

namespace VaultraMcp.Core.Data;

/// <summary>
/// Reusable DB-first SQL script bootstrapper for idempotent SQLite schemas
/// (001_init_control_plane.sql, 002_init_sqlite_store.sql, 003_init_obsidian_sidecar.sql).
/// </summary>
public static class SqlScriptRunner
{
    public static void EnsureSqliteDirectoryExists(string sqlitePath)
    {
        if (string.IsNullOrWhiteSpace(sqlitePath) ||
            sqlitePath.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fullPath = Path.GetFullPath(sqlitePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    public static async Task ExecuteScriptAsync(
        string connectionString,
        string sqlScript,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlScript);

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(ct).ConfigureAwait(false);
        await ExecuteScriptAsync(connection, sqlScript, ct).ConfigureAwait(false);
    }

    public static async Task ExecuteScriptAsync(
        SqliteConnection connection,
        string sqlScript,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlScript);

        var openedHere = connection.State != ConnectionState.Open;
        if (openedHere)
        {
            await connection.OpenAsync(ct).ConfigureAwait(false);
        }

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sqlScript;
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            if (openedHere)
            {
                await connection.CloseAsync().ConfigureAwait(false);
            }
        }
    }

    public static string? ResolveMigrationsDirectory(string? baseDirectoryOverride = null)
    {
        var baseDir = string.IsNullOrWhiteSpace(baseDirectoryOverride)
            ? AppContext.BaseDirectory
            : baseDirectoryOverride;
        if (string.IsNullOrWhiteSpace(baseDir))
        {
            return null;
        }

        var candidate = Path.GetFullPath(Path.Combine(baseDir, "db", "migrations"));
        if (!Directory.Exists(candidate))
        {
            return null;
        }

        try
        {
            if ((File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0)
            {
                return null;
            }
        }
        catch
        {
            return null;
        }

        return candidate;
    }

    public static string? ResolveMigrationFilePath(string scriptFileName, string? baseDirectoryOverride = null)
    {
        if (string.IsNullOrWhiteSpace(scriptFileName) ||
            !scriptFileName.EndsWith(".sql", StringComparison.OrdinalIgnoreCase) ||
            scriptFileName.Contains('\0') ||
            scriptFileName.Contains('/') ||
            scriptFileName.Contains('\\') ||
            scriptFileName.Contains("..", StringComparison.Ordinal) ||
            !string.Equals(Path.GetFileName(scriptFileName), scriptFileName, StringComparison.Ordinal))
        {
            return null;
        }

        var migrationsDir = ResolveMigrationsDirectory(baseDirectoryOverride);
        if (migrationsDir is null)
        {
            return null;
        }

        var dirWithSep = migrationsDir.EndsWith(Path.DirectorySeparatorChar)
            ? migrationsDir
            : migrationsDir + Path.DirectorySeparatorChar;
        var candidate = Path.GetFullPath(Path.Combine(migrationsDir, scriptFileName));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!candidate.StartsWith(dirWithSep, cmp) || !File.Exists(candidate))
        {
            return null;
        }

        try
        {
            if ((File.GetAttributes(candidate) & FileAttributes.ReparsePoint) != 0)
            {
                return null;
            }
        }
        catch
        {
            return null;
        }

        return candidate;
    }

    public static async Task<string> LoadSchemaScriptAsync(
        Assembly assembly,
        string embeddedResourceName,
        string scriptFileName,
        CancellationToken ct = default,
        string? baseDirectoryOverride = null)
    {
        var diskPath = ResolveMigrationFilePath(scriptFileName, baseDirectoryOverride);
        if (diskPath is not null)
        {
            var diskSql = await File.ReadAllTextAsync(diskPath, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(diskSql))
            {
                return diskSql;
            }
        }

        return await LoadEmbeddedScriptAsync(assembly, embeddedResourceName, ct).ConfigureAwait(false);
    }

    public static async Task ExecuteSchemaScriptAsync(
        Assembly assembly,
        string embeddedResourceName,
        string scriptFileName,
        string connectionString,
        CancellationToken ct = default,
        string? baseDirectoryOverride = null)
    {
        var sql = await LoadSchemaScriptAsync(
            assembly,
            embeddedResourceName,
            scriptFileName,
            ct,
            baseDirectoryOverride).ConfigureAwait(false);
        await ExecuteScriptAsync(connectionString, sql, ct).ConfigureAwait(false);
    }

    public static async Task<string> LoadEmbeddedScriptAsync(
        Assembly assembly,
        string resourceName,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        await using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded DB-first schema resource '{resourceName}' was not found in '{assembly.GetName().Name}'.");

        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
    }

    public static async Task ExecuteEmbeddedScriptAsync(
        Assembly assembly,
        string resourceName,
        string connectionString,
        CancellationToken ct = default)
    {
        var sql = await LoadEmbeddedScriptAsync(assembly, resourceName, ct).ConfigureAwait(false);
        await ExecuteScriptAsync(connectionString, sql, ct).ConfigureAwait(false);
    }
}
