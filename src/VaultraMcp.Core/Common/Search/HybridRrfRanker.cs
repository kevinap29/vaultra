using System.Buffers.Binary;
using System.Text;

namespace VaultraMcp.Core.Common.Search;

public sealed record RankedCandidate(string Id, double Score);

/// <summary>
/// Pure search utilities shared across SQLite and Obsidian sidecar providers:
/// Reciprocal Rank Fusion (RRF), float32 cosine similarity, packed IEEE-754 float32 BLOB codec,
/// and SQLite FTS5 query token sanitizer.
/// </summary>
public static class HybridRrfRanker
{
    public const int DefaultRrfK = 60;

    /// <summary>
    /// Fuses vector and lexical ranked lists using weighted Reciprocal Rank Fusion (k = 60 default)
    /// and normalizes scores to [0, 1] relative to the maximum attainable fused score.
    /// </summary>
    public static IReadOnlyList<RankedCandidate> Fuse(
        IReadOnlyList<RankedCandidate> vectorHits,
        IReadOnlyList<RankedCandidate> lexicalHits,
        double vectorWeight = 0.65,
        double lexicalWeight = 0.35,
        int k = DefaultRrfK,
        int limit = 20)
    {
        var safeK = Math.Max(1, k);
        var safeVecWeight = Math.Max(0.0, vectorWeight);
        var safeLexWeight = Math.Max(0.0, lexicalWeight);
        if (safeVecWeight <= 0 && safeLexWeight <= 0)
        {
            safeVecWeight = 0.65;
            safeLexWeight = 0.35;
        }

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        var hasVec = vectorHits.Count > 0;
        var hasLex = lexicalHits.Count > 0;

        for (var i = 0; i < vectorHits.Count; i++)
        {
            var id = vectorHits[i].Id;
            var contrib = safeVecWeight / (safeK + i + 1);
            scores[id] = scores.TryGetValue(id, out var existing) ? existing + contrib : contrib;
        }

        for (var i = 0; i < lexicalHits.Count; i++)
        {
            var id = lexicalHits[i].Id;
            var contrib = safeLexWeight / (safeK + i + 1);
            scores[id] = scores.TryGetValue(id, out var existing) ? existing + contrib : contrib;
        }

        if (scores.Count == 0)
        {
            return [];
        }

        var maxPossible = ((hasVec ? safeVecWeight : 0.0) + (hasLex ? safeLexWeight : 0.0)) / (safeK + 1);
        if (maxPossible <= 0)
        {
            maxPossible = 1.0 / (safeK + 1);
        }

        return scores
            .Select(kv => new RankedCandidate(kv.Key, Math.Round(Math.Clamp(kv.Value / maxPossible, 0.0, 1.0), 4)))
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Id, StringComparer.Ordinal)
            .Take(Math.Clamp(limit, 1, 200))
            .ToArray();
    }

    public static double ComputeCosineSimilarity(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
    {
        if (left.Length == 0 || left.Length != right.Length)
        {
            return 0.0;
        }

        double dot = 0;
        double leftNormSq = 0;
        double rightNormSq = 0;

        for (var i = 0; i < left.Length; i++)
        {
            double a = left[i];
            double b = right[i];
            dot += a * b;
            leftNormSq += a * a;
            rightNormSq += b * b;
        }

        var denom = Math.Sqrt(leftNormSq) * Math.Sqrt(rightNormSq);
        if (denom < 1e-12 || double.IsNaN(denom) || double.IsInfinity(denom))
        {
            return 0.0;
        }

        return Math.Clamp(dot / denom, -1.0, 1.0);
    }

    public static byte[] FloatArrayToBytes(ReadOnlySpan<float> vector)
    {
        var bytes = new byte[vector.Length * sizeof(float)];
        for (var i = 0; i < vector.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * sizeof(float), sizeof(float)), vector[i]);
        }

        return bytes;
    }

    public static float[] BytesToFloatArray(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length == 0 || bytes.Length % sizeof(float) != 0)
        {
            return [];
        }

        var count = bytes.Length / sizeof(float);
        var result = new float[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.Slice(i * sizeof(float), sizeof(float)));
        }

        return result;
    }

    /// <summary>
    /// Converts a raw user search string into a syntax-safe SQLite FTS5 MATCH expression.
    /// Every whitespace token containing alphanumeric characters is double-quoted with internal quotes escaped,
    /// neutralising FTS5 operators (<c>-</c>, <c>:</c>, <c>*</c>, <c>^</c>, <c>AND</c>, <c>OR</c>, <c>NOT</c>, <c>NEAR</c>)
    /// so hyphenated UUIDs and arbitrary punctuation never throw FTS5 syntax errors.
    /// </summary>
    public static string SanitizeFts5Query(string? rawQuery)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
        {
            return string.Empty;
        }

        var tokens = rawQuery.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var safeTerms = new List<string>(tokens.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var token in tokens)
        {
            var sb = new StringBuilder(token.Length);
            var hasAlphaNum = false;
            foreach (var ch in token)
            {
                if (char.IsControl(ch))
                {
                    continue;
                }

                if (char.IsLetterOrDigit(ch))
                {
                    hasAlphaNum = true;
                }

                sb.Append(ch);
            }

            if (!hasAlphaNum)
            {
                continue;
            }

            var cleaned = sb.ToString().Trim('"', '\'', '*', '^', ':', '(', ')', '{', '}', '+', '-');
            if (cleaned.Length == 0 || !cleaned.Any(char.IsLetterOrDigit))
            {
                continue;
            }

            if (!seen.Add(cleaned))
            {
                continue;
            }

            var escaped = cleaned.Replace("\"", "\"\"", StringComparison.Ordinal);
            safeTerms.Add($"\"{escaped}\"");

            if (safeTerms.Count >= 32)
            {
                break;
            }
        }

        return safeTerms.Count == 0 ? string.Empty : string.Join(" OR ", safeTerms);
    }

    public static double NormalizeBm25Score(double rawBm25)
    {
        // SQLite FTS5 bm25() returns negative values where more negative means better match.
        var positive = Math.Max(0.0, -rawBm25);
        return Math.Round(positive / (1.0 + positive), 4);
    }
}
