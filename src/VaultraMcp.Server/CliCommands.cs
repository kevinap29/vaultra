using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common;
using VaultraMcp.Core.Common.Security;
using VaultraMcp.Core.Data;
using VaultraMcp.Core.Infrastructure.System;
using VaultraMcp.Embeddings.Http;

namespace VaultraMcp.Server;

/// <summary>
/// Friendly developer &amp; operator CLI subcommands:
/// <c>init</c>, <c>hash-passphrase</c>, <c>doctor</c>, <c>download-model</c>, <c>mirror-sync</c>, and <c>update</c>.
/// </summary>
public static partial class CliCommands
{
    public const string DefaultOnnxModelUrl = "https://huggingface.co/Qdrant/bge-small-en-v1.5-onnx-q/resolve/main/model_optimized.onnx";
    public const string DefaultOnnxVocabUrl = "https://huggingface.co/BAAI/bge-small-en-v1.5/resolve/main/vocab.txt";
    public const string DefaultOnnxModelSha256 = "51f1bd0addd6e859e42c2c8021a5e5461385bb676a649f4b269aa445449f2431";
    public const string DefaultOnnxVocabSha256 = "07eced375cec144d27c900241f3e339478dec958f92fddbc551f295c992038a3";
    public const long DefaultOnnxModelMinBytes = 10_000_000L;
    public const long DefaultOnnxVocabMinBytes = 100_000L;

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.Compiled)]
    private static partial Regex Sha256HexRegex();

    public static bool IsCliSubcommand(string[] args)
    {
        if (args.Length == 0)
        {
            return false;
        }

        return args[0].ToLowerInvariant() is
            "init" or
            "hash-passphrase" or
            "doctor" or
            "download-model" or
            "mirror-sync" or
            "update" or
            "version" or
            "--version" or
            "-v" or
            "help" or
            "--help" or
            "-h";
    }

    public static Task<int> ExecuteAsync(
        string[] args,
        TextWriter? stdout = null,
        TextWriter? stderr = null,
        HttpClient? httpClient = null,
        CancellationToken ct = default,
        TextReader? stdin = null)
    {
        stdout ??= Console.Out;
        stderr ??= Console.Error;

        if (args.Length == 0)
        {
            PrintUsage(stdout);
            return Task.FromResult(0);
        }

        var subcommand = args[0].ToLowerInvariant();
        var rest = args[1..];

        return subcommand switch
        {
            "init" => RunInitAsync(rest, stdout, stderr, ct),
            "hash-passphrase" => RunHashPassphraseAsync(rest, stdin, stdout, stderr, ct),
            "doctor" => RunDoctorAsync(rest, stdout, stderr, ct),
            "download-model" => RunDownloadModelAsync(rest, stdout, stderr, httpClient, ct),
            "mirror-sync" => RunMirrorSyncAsync(rest, stdout, stderr, ct),
            "update" => SelfUpdateCommand.ExecuteAsync(rest, stdout, stderr, ct, stdin: stdin),
            "version" or "--version" or "-v" => RunVersionAsync(stdout),
            "help" or "--help" or "-h" => RunHelpAsync(stdout),
            _ => Task.FromResult(1)
        };
    }

    private static Task<int> RunVersionAsync(TextWriter stdout)
    {
        stdout.WriteLine($"vaultra v{VaultraVersion.Current}");
        return Task.FromResult(0);
    }

    private static Task<int> RunHelpAsync(TextWriter stdout)
    {
        PrintUsage(stdout);
        return Task.FromResult(0);
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("Vaultra MCP — Pluggable, Local-First Memory Vault for AI Agents");
        writer.WriteLine();
        writer.WriteLine("Usage:");
        writer.WriteLine("  vaultra [--config <path>]                  Start HTTP + Operator Dashboard + /mcp server");
        writer.WriteLine("  vaultra --stdio [--config <path>]          Start local stdio MCP server (logs to stderr)");
        writer.WriteLine("  vaultra init [options]                     Generate a clean vaultra.json config file");
        writer.WriteLine("  vaultra hash-passphrase [--stdin]          Generate PBKDF2-SHA256 OwnerPassphraseHash (masked prompt or stdin)");
        writer.WriteLine("  vaultra doctor [--config <path>]           Run diagnostics on control plane, storage, embedding & mirror");
        writer.WriteLine("  vaultra download-model [options]           Download & SHA-256 verify ONNX embedding model");
        writer.WriteLine("  vaultra mirror-sync [--namespace <ns>]     Trigger full one-way Obsidian/Markdown mirror sync");
        writer.WriteLine("  vaultra update [options]                   Check for or install the latest GitHub release");
        writer.WriteLine("  vaultra --version                          Print Vaultra MCP version and exit");
    }

    private static async Task<int> RunInitAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        var provider = VaultraConstants.StorageProviders.Sqlite;
        var embedding = VaultraConstants.EmbeddingProviders.None;
        var outputPath = "vaultra.json";
        var force = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--provider" when i + 1 < args.Length:
                    provider = args[++i].Trim().ToLowerInvariant();
                    break;
                case "--embedding" when i + 1 < args.Length:
                    embedding = args[++i].Trim().ToLowerInvariant();
                    break;
                case "--output" when i + 1 < args.Length:
                    outputPath = args[++i].Trim();
                    break;
                case "--force" or "-f":
                    force = true;
                    break;
                default:
                    stderr.WriteLine($"[error] Unknown option for init: '{args[i]}'.");
                    return 1;
            }
        }

        if (provider is not (VaultraConstants.StorageProviders.Sqlite or VaultraConstants.StorageProviders.Qdrant or VaultraConstants.StorageProviders.Obsidian))
        {
            stderr.WriteLine($"[error] Unsupported storage provider '{provider}'. Expected: sqlite, qdrant, obsidian.");
            return 1;
        }

        if (embedding is not (VaultraConstants.EmbeddingProviders.None or VaultraConstants.EmbeddingProviders.Onnx or VaultraConstants.EmbeddingProviders.Ollama or VaultraConstants.EmbeddingProviders.OpenAi or VaultraConstants.EmbeddingProviders.Gemini))
        {
            stderr.WriteLine($"[error] Unsupported embedding provider '{embedding}'. Expected: none, onnx, ollama, openai, gemini.");
            return 1;
        }

        var fullOutput = Path.GetFullPath(outputPath);
        if (File.Exists(fullOutput) && !force)
        {
            stderr.WriteLine($"[error] Output file already exists: '{fullOutput}'. Re-run with --force to overwrite.");
            return 1;
        }

        var options = new VaultraOptions();
        options.Storage.Provider = provider;
        options.Embedding.Provider = embedding;
        options.Embedding.Preset = embedding switch
        {
            VaultraConstants.EmbeddingProviders.Onnx => "bge-small-en-v1.5",
            VaultraConstants.EmbeddingProviders.Ollama => "nomic-embed-text",
            VaultraConstants.EmbeddingProviders.OpenAi => "text-embedding-3-small",
            VaultraConstants.EmbeddingProviders.Gemini => "gemini-embedding-001",
            _ => string.Empty
        };

        if (provider == VaultraConstants.StorageProviders.Qdrant)
        {
            options.Storage.Qdrant.PrimaryCollection = "vaultra_memory";
        }
        else if (provider == VaultraConstants.StorageProviders.Obsidian)
        {
            options.Storage.Obsidian.VaultPath = "./vault";
        }

        var rootDoc = new
        {
            AllowedHosts = "localhost;127.0.0.1",
            Vaultra = options
        };

        var dir = Path.GetDirectoryName(fullOutput);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(rootDoc, IndentedJson);
        await File.WriteAllTextAsync(fullOutput, json + Environment.NewLine, new UTF8Encoding(false), ct).ConfigureAwait(false);

        stdout.WriteLine($"[ok] Created Vaultra MCP config at '{fullOutput}' (storage={provider}, embedding={embedding}).");
        stdout.WriteLine("Next steps:");
        stdout.WriteLine("  1. Set Vaultra.Auth.OwnerPassphraseHash via: vaultra hash-passphrase (interactive) or echo <pass> | vaultra hash-passphrase --stdin");
        if (embedding == VaultraConstants.EmbeddingProviders.Onnx)
        {
            stdout.WriteLine("  2. Provision ONNX model via: vaultra download-model");
        }

        stdout.WriteLine($"  3. Verify configuration via: vaultra doctor --config \"{outputPath}\"");
        return 0;
    }

    private static async Task<int> RunHashPassphraseAsync(
        string[] args,
        TextReader? stdin,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        string? passphrase;

        if (args.Length == 1 && string.Equals(args[0], "--stdin", StringComparison.OrdinalIgnoreCase))
        {
            passphrase = await ReadPassphraseFromStreamAsync(stdin ?? Console.In, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(passphrase))
            {
                stderr.WriteLine("[error] No passphrase received on stdin.");
                return 1;
            }
        }
        else if (args.Length == 0)
        {
            if (stdin is not null || Console.IsInputRedirected)
            {
                passphrase = await ReadPassphraseFromStreamAsync(stdin ?? Console.In, ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(passphrase))
                {
                    stderr.WriteLine("[error] No passphrase received on stdin.");
                    return 1;
                }
            }
            else
            {
                stderr.Write("Enter owner passphrase: ");
                var first = ReadMaskedConsoleLine();
                stderr.WriteLine();
                if (string.IsNullOrEmpty(first))
                {
                    stderr.WriteLine("[error] Owner passphrase must not be empty.");
                    return 1;
                }

                stderr.Write("Confirm owner passphrase: ");
                var second = ReadMaskedConsoleLine();
                stderr.WriteLine();
                if (!string.Equals(first, second, StringComparison.Ordinal))
                {
                    stderr.WriteLine("[error] Passphrases do not match.");
                    return 1;
                }

                passphrase = first;
            }
        }
        else if (args.Length == 1 && !args[0].StartsWith("--", StringComparison.Ordinal))
        {
            if (string.IsNullOrEmpty(args[0]))
            {
                stderr.WriteLine("[error] Usage: vaultra hash-passphrase [--stdin]");
                return 1;
            }

            stderr.WriteLine("[warn] Passing a passphrase as a positional CLI argument exposes it in shell history and process listings. Prefer running 'vaultra hash-passphrase' interactively or piping via '--stdin'.");
            passphrase = args[0];
        }
        else
        {
            stderr.WriteLine("[error] Usage: vaultra hash-passphrase [--stdin]");
            return 1;
        }

        stdout.WriteLine(CryptoTokenHelper.HashPassphrasePbkdf2(passphrase));
        return 0;
    }

    private static async Task<string?> ReadPassphraseFromStreamAsync(TextReader reader, CancellationToken ct)
    {
        var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
        return line?.TrimEnd('\r', '\n');
    }

    private static string ReadMaskedConsoleLine()
    {
        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0)
                {
                    sb.Length--;
                }

                continue;
            }

            if (key.KeyChar != '\0' && !char.IsControl(key.KeyChar))
            {
                sb.Append(key.KeyChar);
            }
        }

        return sb.ToString();
    }

    private static async Task<int> RunDoctorAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        try
        {
            using var host = BuildCliHost(args);
            var options = host.Services.GetRequiredService<IOptions<VaultraOptions>>().Value;
            var dbInit = host.Services.GetRequiredService<DbFirstSchemaInitializer>();
            var dbFactory = host.Services.GetRequiredService<IDbContextFactory<ControlPlaneDbContext>>();
            var store = host.Services.GetRequiredService<IMemoryStore>();
            var embedding = host.Services.GetRequiredService<IEmbeddingProvider>();
            var mirror = host.Services.GetRequiredService<IMemoryMirror>();

            var allHealthy = true;

            stdout.WriteLine("Vaultra MCP Doctor Diagnostics");
            stdout.WriteLine("------------------------------");

            // 1. Control plane SQLite
            await dbInit.InitializeAsync(ct).ConfigureAwait(false);
            await using var db = await dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
            var controlOk = await db.Database.CanConnectAsync(ct).ConfigureAwait(false);
            stdout.WriteLine($"[{(controlOk ? "PASS" : "FAIL")}] Control Plane SQLite: {options.ControlPlaneSqlitePath}");
            if (!controlOk)
            {
                allHealthy = false;
            }

            // 2. Active storage store
            var storeHealth = await store.CheckHealthAsync(ct).ConfigureAwait(false);
            stdout.WriteLine($"[{(storeHealth.IsHealthy ? "PASS" : "FAIL")}] Storage ({store.ProviderId}): {storeHealth.Message}");
            if (storeHealth.IsHealthy)
            {
                var namespaces = await store.ListNamespacesAsync(ct).ConfigureAwait(false);
                stdout.WriteLine($"       Namespaces ({namespaces.Count}): {string.Join(", ", namespaces.Select(n => $"{n.Name}({n.Count})"))}");
            }
            else
            {
                allHealthy = false;
            }

            // 3. Embedding provider
            var embedStatus = embedding.GetStatus();
            var embedLevel = embedStatus.IsReady
                ? "PASS"
                : store.Capabilities.SupportsFullTextSearch
                    ? "WARN"
                    : "FAIL";
            stdout.WriteLine($"[{embedLevel}] Embedding ({embedStatus.ProviderId}/{embedStatus.ModelName}, {embedStatus.Dimensions}d, {embedStatus.Mode}): {(embedStatus.IsReady ? "Ready" : embedStatus.ErrorMessage ?? "Not ready")}");
            if (embedLevel == "FAIL")
            {
                allHealthy = false;
            }

            // 4. Mirror
            var mirrorStatus = mirror.GetStatus();
            stdout.WriteLine($"[INFO] Mirror ({mirrorStatus.MirrorId}): {(mirrorStatus.Enabled ? $"Enabled -> {mirrorStatus.TargetPath}" : "Disabled")}");

            // 5. Runtime memory & cgroup limit
            using var proc = Process.GetCurrentProcess();
            var workingSetMb = Math.Round(proc.WorkingSet64 / (1024.0 * 1024.0), 1);
            var limitMb = LinuxCgroupMemoryReader.ResolveProcessMemoryLimitMb();
            stdout.WriteLine($"[INFO] Memory: {workingSetMb} MB working set / {limitMb} MB limit");

            // 6. Auth readiness
            var hasPassphrase = !string.IsNullOrWhiteSpace(options.Auth.OwnerPassphraseHash);
            stdout.WriteLine($"[{(hasPassphrase ? "PASS" : "WARN")}] Owner Passphrase Hash: {(hasPassphrase ? "Configured" : "Not set (Dashboard login disabled in Production)")}");

            return allHealthy ? 0 : 1;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            stderr.WriteLine($"[error] Doctor diagnostics failed ({ex.GetType().Name}).");
            return 1;
        }
    }

    private static async Task<int> RunDownloadModelAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        HttpClient? httpClient,
        CancellationToken ct)
    {
        var preset = "bge-small-en-v1.5";
        var targetDir = "models/bge-small-en-v1.5-onnx-q";
        var force = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--preset" when i + 1 < args.Length:
                    preset = args[++i].Trim();
                    break;
                case "--dir" when i + 1 < args.Length:
                    targetDir = args[++i].Trim();
                    break;
                case "--force" or "-f":
                    force = true;
                    break;
                default:
                    stderr.WriteLine($"[error] Unknown option for download-model: '{args[i]}'.");
                    return 1;
            }
        }

        if (!string.Equals(preset, "bge-small-en-v1.5", StringComparison.OrdinalIgnoreCase))
        {
            stderr.WriteLine($"[error] Unknown ONNX download preset '{preset}'. Supported: bge-small-en-v1.5.");
            return 1;
        }

        var fullDir = Path.GetFullPath(targetDir);
        Directory.CreateDirectory(fullDir);

        var ownsClient = httpClient is null;
        var client = httpClient ?? new HttpClient { Timeout = TimeSpan.FromMinutes(5) };

        try
        {
            var okModel = await DownloadAndVerifyFileAsync(
                client,
                DefaultOnnxModelUrl,
                Path.Combine(fullDir, "model_optimized.onnx"),
                DefaultOnnxModelMinBytes,
                DefaultOnnxModelSha256,
                force,
                stdout,
                stderr,
                ct).ConfigureAwait(false);

            if (!okModel)
            {
                return 1;
            }

            var okVocab = await DownloadAndVerifyFileAsync(
                client,
                DefaultOnnxVocabUrl,
                Path.Combine(fullDir, "vocab.txt"),
                DefaultOnnxVocabMinBytes,
                DefaultOnnxVocabSha256,
                force,
                stdout,
                stderr,
                ct).ConfigureAwait(false);

            if (!okVocab)
            {
                return 1;
            }

            stdout.WriteLine($"[done] ONNX embedding model ready in: {fullDir}");
            return 0;
        }
        finally
        {
            if (ownsClient)
            {
                client.Dispose();
            }
        }
    }

    internal static async Task<bool> DownloadAndVerifyFileAsync(
        HttpClient httpClient,
        string url,
        string destinationPath,
        long minBytes,
        string expectedSha256,
        bool force,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            stderr.WriteLine($"[error] Refusing non-HTTPS URL: {url}");
            return false;
        }

        var normalizedExpected = (expectedSha256 ?? string.Empty).Trim().ToLowerInvariant();
        if (!Sha256HexRegex().IsMatch(normalizedExpected))
        {
            stderr.WriteLine($"[error] Invalid expected SHA-256 digest: '{expectedSha256}' (must be 64 hex chars).");
            return false;
        }

        var fileName = Path.GetFileName(destinationPath);
        if (!force && File.Exists(destinationPath))
        {
            var existingInfo = new FileInfo(destinationPath);
            var existingHash = await ComputeFileSha256Async(destinationPath, ct).ConfigureAwait(false);
            if (existingInfo.Length >= minBytes && string.Equals(existingHash, normalizedExpected, StringComparison.Ordinal))
            {
                stdout.WriteLine($"[skip] {fileName} already exists and matches pinned sha256 ({existingInfo.Length} bytes).");
                return true;
            }

            stderr.WriteLine($"[error] Existing {fileName} failed integrity check (expected sha256:{normalizedExpected}). Re-run with --force to replace.");
            return false;
        }

        var tmpPath = destinationPath + ".tmp";
        try
        {
            stdout.WriteLine($"[download] {url} -> {destinationPath}");
            using var response = await httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                stderr.WriteLine($"[error] Download failed for {fileName}: HTTP {(int)response.StatusCode}.");
                return false;
            }

            await using (var remoteStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var fileStream = File.Create(tmpPath))
            {
                await remoteStream.CopyToAsync(fileStream, ct).ConfigureAwait(false);
            }

            var downloadedSize = new FileInfo(tmpPath).Length;
            if (downloadedSize < minBytes)
            {
                stderr.WriteLine($"[error] Downloaded {fileName} is unexpectedly small ({downloadedSize} bytes < {minBytes}).");
                return false;
            }

            var actualHash = await ComputeFileSha256Async(tmpPath, ct).ConfigureAwait(false);
            if (!string.Equals(actualHash, normalizedExpected, StringComparison.Ordinal))
            {
                stderr.WriteLine($"[error] SHA-256 mismatch for {fileName}: got {actualHash}, expected {normalizedExpected}.");
                return false;
            }

            File.Move(tmpPath, destinationPath, overwrite: true);
            stdout.WriteLine($"[ok] {fileName} ({downloadedSize} bytes, sha256:{actualHash} verified)");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            stderr.WriteLine($"[error] Download failed for {fileName} ({ex.GetType().Name}).");
            return false;
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                try
                {
                    File.Delete(tmpPath);
                }
                catch
                {
                }
            }
        }
    }

    private static async Task<string> ComputeFileSha256Async(string filePath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static async Task<int> RunMirrorSyncAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken ct)
    {
        string? targetNamespace = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--namespace", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                targetNamespace = args[++i].Trim();
            }
            else if (string.Equals(args[i], "--config", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                i++; // handled by config builder
            }
            else if (args[i].StartsWith("--config=", StringComparison.OrdinalIgnoreCase))
            {
                // handled by config builder
            }
            else
            {
                stderr.WriteLine($"[error] Unknown option for mirror-sync: '{args[i]}'.");
                return 1;
            }
        }

        try
        {
            using var host = BuildCliHost(args);
            var options = host.Services.GetRequiredService<IOptions<VaultraOptions>>().Value;
            var store = host.Services.GetRequiredService<IMemoryStore>();
            var mirror = host.Services.GetRequiredService<IMemoryMirror>();

            if (!mirror.IsEnabled)
            {
                stderr.WriteLine("[error] Mirror is disabled in configuration. Enable Vaultra:Mirror:Obsidian:Enabled and TargetPath first.");
                return 1;
            }

            var ns = string.IsNullOrWhiteSpace(targetNamespace)
                ? options.Storage.GetEffectiveDefaultNamespace()
                : targetNamespace;

            var summary = await mirror.FullSyncAsync(store, ns, ct).ConfigureAwait(false);
            stdout.WriteLine($"[ok] Mirror sync completed for namespace '{ns}': synced={summary.SyncedCount}, deleted={summary.DeletedCount}, skipped={summary.SkippedCount} ({summary.DurationMs} ms).");
            return 0;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            stderr.WriteLine($"[error] Mirror sync failed ({ex.GetType().Name}).");
            return 1;
        }
    }

    private static IHost BuildCliHost(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = ServiceCollectionExtensions.StripCustomCliFlags(args)
        });
        ServiceCollectionExtensions.AddOptionalConfigFile(builder.Configuration, args);
        builder.Logging.ClearProviders();
        builder.Services.AddVaultraCoreServices(builder.Configuration);
        return builder.Build();
    }
}
