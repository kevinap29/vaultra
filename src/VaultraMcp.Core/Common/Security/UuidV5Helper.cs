using System.Security.Cryptography;
using System.Text;

namespace VaultraMcp.Core.Common.Security;

/// <summary>
/// RFC 4122 UUIDv5 implementation with 100% byte-for-byte parity to central-memory-mcp
/// and Python's <c>uuid.uuid5(uuid.NAMESPACE_URL, id_seed)</c>.
/// </summary>
public static class UuidV5Helper
{
    public static readonly Guid NamespaceUrl = new("6ba7b811-9dad-11d1-80b4-00c04fd430c8");

    public static Guid Create(Guid namespaceId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        Span<byte> namespaceBytes = stackalloc byte[16];
        namespaceId.TryWriteBytes(namespaceBytes, bigEndian: true, out _);

        var nameBytes = Encoding.UTF8.GetBytes(name);
        var buffer = new byte[16 + nameBytes.Length];
        namespaceBytes.CopyTo(buffer);
        nameBytes.CopyTo(buffer.AsSpan(16));

        var hash = SHA1.HashData(buffer);
        Span<byte> uuidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(uuidBytes);

        // Set version to 5 (0101xxxx)
        uuidBytes[6] = (byte)((uuidBytes[6] & 0x0F) | 0x50);
        // Set variant to RFC 4122 (10xxxxxx)
        uuidBytes[8] = (byte)((uuidBytes[8] & 0x3F) | 0x80);

        return new Guid(uuidBytes, bigEndian: true);
    }

    /// <summary>
    /// Computes the deterministic point UUID matching central-memory-mcp:
    /// - topic_key non-empty -> "{category}:{repo_name}:{subdir}:{normalized_key}"
    /// - category == "blueprint" -> "blueprint:{repo_name}:{subdir}"
    /// - otherwise -> "{category}:{repo_name}:{subdir}:{content}"
    /// </summary>
    public static string ComputeMemoryPointId(
        string category,
        string repoName,
        string subdir,
        string content,
        string? topicKey = null)
    {
        var normalizedKey = (topicKey ?? string.Empty).Trim();
        string idSeed;

        if (!string.IsNullOrEmpty(normalizedKey))
        {
            idSeed = $"{category}:{repoName}:{subdir}:{normalizedKey}";
        }
        else if (string.Equals(category, VaultraConstants.MemoryCategories.Blueprint, StringComparison.Ordinal))
        {
            idSeed = $"blueprint:{repoName}:{subdir}";
        }
        else
        {
            idSeed = $"{category}:{repoName}:{subdir}:{content}";
        }

        return Create(NamespaceUrl, idSeed).ToString("D");
    }
}
