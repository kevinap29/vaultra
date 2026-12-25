namespace VaultraMcp.Core.Data.Entities;

public sealed class AppSettingEntity
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }
}

public sealed class AdminSessionEntity
{
    public string Id { get; set; } = string.Empty;
    public string SessionTokenHash { get; set; } = string.Empty;
    public string ClientIp { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? LastSeenUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
}

public sealed class OAuthClientEntity
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ClientSecretHash { get; set; } = string.Empty;
    public string ClientSecretFingerprint { get; set; } = string.Empty;
    public string? PreviousSecretHash { get; set; }
    public string? PreviousSecretFingerprint { get; set; }
    public DateTime? PreviousSecretExpiresUtc { get; set; }
    public string AllowedScopes { get; set; } = "mcp:tools";
    public bool Enabled { get; set; } = true;
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
}

public sealed class OAuthConsentRequestEntity
{
    public string Id { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string Scope { get; set; } = "mcp:tools";
    public string? State { get; set; }
    public string CodeChallenge { get; set; } = string.Empty;
    public string CodeChallengeMethod { get; set; } = "S256";
    public string? PollTokenHash { get; set; }
    public string Status { get; set; } = "pending";
    public string SourceIp { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? DecidedUtc { get; set; }
    public string? DecisionReason { get; set; }
}

public sealed class OAuthAuthCodeEntity
{
    public string CodeHash { get; set; } = string.Empty;
    public string? ConsentRequestId { get; set; }
    public string ClientId { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public string Scope { get; set; } = "mcp:tools";
    public string CodeChallenge { get; set; } = string.Empty;
    public string CodeChallengeMethod { get; set; } = "S256";
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? ConsumedUtc { get; set; }
}

public sealed class OAuthRefreshTokenEntity
{
    public string Id { get; set; } = string.Empty;
    public string FamilyId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientLabel { get; set; } = "OAuth 2.1 Client";
    public string TokenHash { get; set; } = string.Empty;
    public string TokenFingerprint { get; set; } = string.Empty;
    public string Scope { get; set; } = "mcp:tools";
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public DateTime? RotatedUtc { get; set; }
    public string? ReplacedById { get; set; }
    public DateTime? RevokedUtc { get; set; }
    public string? RevokeReason { get; set; }
}

public sealed class OAuthAccessTokenEntity
{
    public string Id { get; set; } = string.Empty;
    public string FamilyId { get; set; } = string.Empty;
    public string ClientId { get; set; } = string.Empty;
    public string ClientLabel { get; set; } = "OAuth 2.1 Client";
    public string TokenHash { get; set; } = string.Empty;
    public string TokenFingerprint { get; set; } = string.Empty;
    public string Scope { get; set; } = "mcp:tools";
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
}

public sealed class PersonalAccessTokenEntity
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public string TokenFingerprint { get; set; } = string.Empty;
    public string Scope { get; set; } = "mcp:tools";
    public DateTime CreatedUtc { get; set; }
    public DateTime? ExpiresUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
}

public sealed class McpAuditLogEntity
{
    public string Id { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
    public string ClientLabel { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public string Detail { get; set; } = string.Empty;
    public string? RequestId { get; set; }
    public string? SourceIp { get; set; }
}
