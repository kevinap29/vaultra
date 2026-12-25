using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using VaultraMcp.Abstractions;
using VaultraMcp.Core.Common.Security;

namespace VaultraMcp.Core.Common.Markdown;

/// <summary>
/// Shared DRY YAML frontmatter + Markdown body + <c>[[wikilinks]]</c> codec used by both
/// Obsidian Primary Store (Mode A) and Obsidian One-Way Mirror (Mode B).
/// </summary>
public static partial class MarkdownMemoryCodec
{
    private const string LinksSectionStart = "<!-- vaultra:links:start -->";
    private const string LinksSectionEnd = "<!-- vaultra:links:end -->";

    private static readonly HashSet<string> WindowsReservedFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    [GeneratedRegex(@"\[\[([^\]|#]+)(?:#[^\]|]*)?(?:\|[^\]]*)?\]\]", RegexOptions.Compiled, 100)]
    private static partial Regex WikilinkRegex();

    [GeneratedRegex(@"<!--\s*vaultra:links:start\s*-->[\s\S]*?<!--\s*vaultra:links:end\s*-->", RegexOptions.Compiled, 100)]
    private static partial Regex ManagedLinksBlockRegex();

    public static string Serialize(
        MemoryRecord record,
        bool includeWikilinks = true,
        string preset = "obsidian")
    {
        ArgumentNullException.ThrowIfNull(record);

        var sb = new StringBuilder(512);
        sb.Append("---\n");
        WriteScalar(sb, "id", record.Id);
        WriteScalar(sb, "namespace", string.IsNullOrWhiteSpace(record.Namespace) ? VaultraConstants.DefaultNamespace : record.Namespace);
        WriteScalar(sb, "category", string.IsNullOrWhiteSpace(record.Category) ? VaultraConstants.MemoryCategories.Note : record.Category!);
        WriteScalar(sb, "repo_name", string.IsNullOrWhiteSpace(record.RepoName) ? VaultraConstants.DefaultRepoName : record.RepoName!);
        WriteScalar(sb, "subdir", string.IsNullOrWhiteSpace(record.Subdir) ? VaultraConstants.DefaultSubdir : record.Subdir!);

        if (!string.IsNullOrWhiteSpace(record.TopicKey))
        {
            WriteScalar(sb, "topic_key", record.TopicKey);
        }

        if (record.StoredAt.HasValue)
        {
            sb.Append("stored_at: ").Append(record.StoredAt.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(record.StoredBy))
        {
            WriteScalar(sb, "stored_by", record.StoredBy);
        }

        var tags = NormalizeList(record.Tags);
        WriteList(sb, "tags", tags);

        var links = NormalizeLinks(record.Links);
        if (links.Count > 0)
        {
            WriteList(sb, "links", links);
        }

        sb.Append("---\n\n");

        var body = (record.Document ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();
        sb.Append(body);

        var isPlainMarkdown = string.Equals(preset?.Trim(), "plain-markdown", StringComparison.OrdinalIgnoreCase);
        if (includeWikilinks && !isPlainMarkdown && links.Count > 0)
        {
            sb.Append("\n\n").Append(LinksSectionStart).Append('\n');
            sb.Append("## Links\n");
            foreach (var link in links)
            {
                sb.Append("- [[").Append(link).Append("]]\n");
            }

            sb.Append(LinksSectionEnd);
        }

        sb.Append('\n');
        return sb.ToString();
    }

    public static MemoryRecord Parse(
        string markdown,
        string defaultNamespace = VaultraConstants.DefaultNamespace,
        string? relativeSourcePath = null,
        long? fallbackStoredAt = null)
    {
        var normalized = (markdown ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal);
        var scalars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var body = normalized;

        if (TrySplitFrontmatter(normalized, out var yamlBlock, out var remainder))
        {
            ParseYamlBlock(yamlBlock, scalars, lists);
            body = remainder;
        }

        var cleanedBody = StripManagedLinksBlock(body).Trim();

        var ns = GetScalar(scalars, "namespace") ?? defaultNamespace;
        var category = GetScalar(scalars, "category") ?? VaultraConstants.MemoryCategories.Note;
        var repoName = GetScalar(scalars, "repo_name") ?? VaultraConstants.DefaultRepoName;
        var subdir = GetScalar(scalars, "subdir") ?? VaultraConstants.DefaultSubdir;
        var topicKey = GetScalar(scalars, "topic_key");
        var storedBy = GetScalar(scalars, "stored_by") ?? "obsidian";

        long? storedAt = null;
        if (scalars.TryGetValue("stored_at", out var rawStoredAt) &&
            long.TryParse(rawStoredAt.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedTs))
        {
            storedAt = parsedTs;
        }
        else if (fallbackStoredAt.HasValue)
        {
            storedAt = fallbackStoredAt.Value;
        }

        var tags = lists.TryGetValue("tags", out var rawTags)
            ? NormalizeList(rawTags)
            : [];

        var allLinks = new List<string>();
        if (lists.TryGetValue("links", out var frontmatterLinks))
        {
            allLinks.AddRange(frontmatterLinks);
        }

        allLinks.AddRange(ExtractWikilinks(body));
        var links = NormalizeLinks(allLinks);

        var id = GetScalar(scalars, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            var seed = !string.IsNullOrWhiteSpace(relativeSourcePath)
                ? $"obsidian:{ns}:{relativeSourcePath.Replace('\\', '/')}"
                : $"obsidian:{ns}:{category}:{repoName}:{cleanedBody}";
            id = UuidV5Helper.Create(UuidV5Helper.NamespaceUrl, seed).ToString("D");
        }

        return new MemoryRecord(
            Id: id,
            Namespace: ns,
            Score: null,
            Document: cleanedBody,
            Category: category,
            RepoName: repoName,
            Subdir: subdir,
            Tags: tags,
            TopicKey: string.IsNullOrWhiteSpace(topicKey) ? null : topicKey,
            Links: links,
            GitTreeHash: GetScalar(scalars, "git_tree_hash"),
            BlueprintFingerprint: GetScalar(scalars, "blueprint_fingerprint"),
            StoredAt: storedAt,
            StoredBy: storedBy,
            SourcePath: relativeSourcePath,
            RawPayload: null);
    }

    public static string BuildSafeFileName(MemoryRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var catSlug = SanitizeSlug(record.Category, "note", 24);
        var subjectSource = !string.IsNullOrWhiteSpace(record.TopicKey)
            ? record.TopicKey
            : !string.IsNullOrWhiteSpace(record.RepoName)
                ? record.RepoName
                : "memory";
        var subjectSlug = SanitizeSlug(subjectSource, "memory", 48);

        var compactId = new string((record.Id ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (compactId.Length > 12)
        {
            compactId = compactId[..12];
        }
        else if (compactId.Length == 0)
        {
            compactId = CryptoTokenHelper.Sha256Hex(record.Document ?? string.Empty)[..12];
        }

        var stem = $"{catSlug}--{subjectSlug}--{compactId}";
        if (WindowsReservedFileNames.Contains(stem))
        {
            stem = "mem--" + stem;
        }

        return stem + ".md";
    }

    public static string RenderPreview(MemoryRecord record, bool includeWikilinks = true, int maxChars = 1200)
    {
        var full = Serialize(record, includeWikilinks);
        return full.Length <= maxChars ? full : full[..maxChars] + "\n...";
    }

    public static IReadOnlyList<string> ExtractWikilinks(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var results = new List<string>();
        try
        {
            foreach (Match match in WikilinkRegex().Matches(text))
            {
                var target = match.Groups[1].Value.Trim();
                if (!string.IsNullOrEmpty(target))
                {
                    results.Add(target);
                }
            }
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }

        return NormalizeLinks(results);
    }

    public static IReadOnlyList<string> NormalizeLinks(IEnumerable<string>? links)
    {
        if (links is null)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var raw in links)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var cleaned = raw.Trim();
            if (cleaned.StartsWith("[[", StringComparison.Ordinal) && cleaned.EndsWith("]]", StringComparison.Ordinal) && cleaned.Length > 4)
            {
                cleaned = cleaned[2..^2].Trim();
            }

            var pipeIndex = cleaned.IndexOf('|');
            if (pipeIndex > 0)
            {
                cleaned = cleaned[..pipeIndex].Trim();
            }

            cleaned = cleaned.Replace("\r", string.Empty, StringComparison.Ordinal)
                .Replace("\n", string.Empty, StringComparison.Ordinal)
                .Trim();

            if (!string.IsNullOrEmpty(cleaned) && seen.Add(cleaned))
            {
                result.Add(cleaned);
            }
        }

        return result;
    }

    private static IReadOnlyList<string> NormalizeList(IEnumerable<string>? items)
    {
        if (items is null)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();
        foreach (var item in items)
        {
            var trimmed = item?.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed) && seen.Add(trimmed))
            {
                list.Add(trimmed);
            }
        }

        return list;
    }

    private static string SanitizeSlug(string? value, string fallback, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        var sb = new StringBuilder(Math.Min(value.Length, maxLen));
        var lastDash = false;
        foreach (var ch in value.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(ch))
            {
                sb.Append(ch);
                lastDash = false;
            }
            else if ((ch is '-' or '_' or ' ' or '/' or '.' or ':') && !lastDash && sb.Length > 0)
            {
                sb.Append('-');
                lastDash = true;
            }

            if (sb.Length >= maxLen)
            {
                break;
            }
        }

        var slug = sb.ToString().Trim('-');
        if (string.IsNullOrEmpty(slug) || WindowsReservedFileNames.Contains(slug))
        {
            return fallback;
        }

        return slug;
    }

    private static void WriteScalar(StringBuilder sb, string key, string value)
    {
        sb.Append(key).Append(": ").Append(FormatYamlScalar(value)).Append('\n');
    }

    private static void WriteList(StringBuilder sb, string key, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            sb.Append(key).Append(": []\n");
            return;
        }

        sb.Append(key).Append(":\n");
        foreach (var val in values)
        {
            sb.Append("  - ").Append(FormatYamlScalar(val)).Append('\n');
        }
    }

    private static string FormatYamlScalar(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        var needsQuotes =
            value != value.Trim() ||
            value.IndexOfAny([':', '#', '"', '\'', '\n', '\r', '\t', '[', ']', '{', '}', ',', '&', '*', '!', '|', '>', '%', '@', '`', '?']) >= 0 ||
            value.StartsWith('-') ||
            string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "null", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "~", StringComparison.Ordinal);

        if (!needsQuotes)
        {
            return value;
        }

        var escaped = value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
        return $"\"{escaped}\"";
    }

    private static bool TrySplitFrontmatter(string text, out string yamlBlock, out string body)
    {
        yamlBlock = string.Empty;
        body = text;

        if (!text.StartsWith("---\n", StringComparison.Ordinal) && !string.Equals(text, "---", StringComparison.Ordinal))
        {
            return false;
        }

        var lines = text.Split('\n');
        var closingIdx = -1;
        for (var i = 1; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed is "---" or "...")
            {
                closingIdx = i;
                break;
            }
        }

        if (closingIdx < 0)
        {
            return false;
        }

        yamlBlock = string.Join('\n', lines[1..closingIdx]);
        body = closingIdx + 1 < lines.Length
            ? string.Join('\n', lines[(closingIdx + 1)..])
            : string.Empty;
        return true;
    }

    private static void ParseYamlBlock(
        string yamlBlock,
        Dictionary<string, string> scalars,
        Dictionary<string, List<string>> lists)
    {
        string? currentListKey = null;

        foreach (var rawLine in yamlBlock.Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var trimmedStart = line.TrimStart();
            if (currentListKey is not null && trimmedStart.StartsWith("- ", StringComparison.Ordinal))
            {
                var item = UnquoteYamlScalar(trimmedStart[2..].Trim());
                if (!string.IsNullOrWhiteSpace(item))
                {
                    lists[currentListKey].Add(item);
                }

                continue;
            }

            currentListKey = null;
            var colonIdx = line.IndexOf(':');
            if (colonIdx <= 0)
            {
                continue;
            }

            var key = line[..colonIdx].Trim();
            var valuePart = line[(colonIdx + 1)..].Trim();

            if (string.IsNullOrEmpty(valuePart))
            {
                currentListKey = key;
                if (!lists.ContainsKey(key))
                {
                    lists[key] = [];
                }

                continue;
            }

            if (valuePart.StartsWith('[') && valuePart.EndsWith(']'))
            {
                var inner = valuePart[1..^1].Trim();
                var parsedItems = new List<string>();
                if (!string.IsNullOrEmpty(inner))
                {
                    foreach (var token in SplitInlineYamlList(inner))
                    {
                        var unquoted = UnquoteYamlScalar(token.Trim());
                        if (!string.IsNullOrWhiteSpace(unquoted))
                        {
                            parsedItems.Add(unquoted);
                        }
                    }
                }

                lists[key] = parsedItems;
                continue;
            }

            scalars[key] = UnquoteYamlScalar(valuePart);
        }
    }

    private static IEnumerable<string> SplitInlineYamlList(string inner)
    {
        var sb = new StringBuilder();
        var inDouble = false;
        var inSingle = false;
        var escaped = false;

        foreach (var ch in inner)
        {
            if (escaped)
            {
                sb.Append(ch);
                escaped = false;
                continue;
            }

            if (ch == '\\' && inDouble)
            {
                sb.Append(ch);
                escaped = true;
                continue;
            }

            if (ch == '"' && !inSingle)
            {
                inDouble = !inDouble;
                sb.Append(ch);
                continue;
            }

            if (ch == '\'' && !inDouble)
            {
                inSingle = !inSingle;
                sb.Append(ch);
                continue;
            }

            if (ch == ',' && !inDouble && !inSingle)
            {
                yield return sb.ToString();
                sb.Clear();
                continue;
            }

            sb.Append(ch);
        }

        if (sb.Length > 0)
        {
            yield return sb.ToString();
        }
    }

    private static string UnquoteYamlScalar(string raw)
    {
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            var inner = raw[1..^1];
            var sb = new StringBuilder(inner.Length);
            for (var i = 0; i < inner.Length; i++)
            {
                if (inner[i] == '\\' && i + 1 < inner.Length)
                {
                    i++;
                    sb.Append(inner[i] switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '"' => '"',
                        '\\' => '\\',
                        var other => other
                    });
                }
                else
                {
                    sb.Append(inner[i]);
                }
            }

            return sb.ToString();
        }

        if (raw.Length >= 2 && raw[0] == '\'' && raw[^1] == '\'')
        {
            return raw[1..^1].Replace("''", "'", StringComparison.Ordinal);
        }

        return raw;
    }

    private static string? GetScalar(Dictionary<string, string> scalars, string key) =>
        scalars.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val) ? val : null;

    private static string StripManagedLinksBlock(string body)
    {
        if (!body.Contains(LinksSectionStart, StringComparison.Ordinal))
        {
            return body;
        }

        try
        {
            return ManagedLinksBlockRegex().Replace(body, string.Empty);
        }
        catch (RegexMatchTimeoutException)
        {
            return body;
        }
    }
}
