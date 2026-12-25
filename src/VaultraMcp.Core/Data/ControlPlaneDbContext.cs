using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using VaultraMcp.Core.Data.Entities;

namespace VaultraMcp.Core.Data;

public sealed class ControlPlaneDbContext(DbContextOptions<ControlPlaneDbContext> options) : DbContext(options)
{
    private const string UtcFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";

    public DbSet<AppSettingEntity> AppSettings => Set<AppSettingEntity>();
    public DbSet<AdminSessionEntity> AdminSessions => Set<AdminSessionEntity>();
    public DbSet<OAuthClientEntity> OAuthClients => Set<OAuthClientEntity>();
    public DbSet<OAuthConsentRequestEntity> OAuthConsentRequests => Set<OAuthConsentRequestEntity>();
    public DbSet<OAuthAuthCodeEntity> OAuthAuthCodes => Set<OAuthAuthCodeEntity>();
    public DbSet<OAuthRefreshTokenEntity> OAuthRefreshTokens => Set<OAuthRefreshTokenEntity>();
    public DbSet<OAuthAccessTokenEntity> OAuthAccessTokens => Set<OAuthAccessTokenEntity>();
    public DbSet<PersonalAccessTokenEntity> PersonalAccessTokens => Set<PersonalAccessTokenEntity>();
    public DbSet<McpAuditLogEntity> AuditLogs => Set<McpAuditLogEntity>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcIsoDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcIsoDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppSettingEntity>(e =>
        {
            e.ToTable("app_settings");
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasColumnName("key");
            e.Property(x => x.Value).HasColumnName("value");
            e.Property(x => x.UpdatedUtc).HasColumnName("updated_utc");
        });

        modelBuilder.Entity<AdminSessionEntity>(e =>
        {
            e.ToTable("admin_sessions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.SessionTokenHash).HasColumnName("session_token_hash");
            e.Property(x => x.ClientIp).HasColumnName("client_ip");
            e.Property(x => x.UserAgent).HasColumnName("user_agent");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.LastSeenUtc).HasColumnName("last_seen_utc");
            e.Property(x => x.RevokedUtc).HasColumnName("revoked_utc");
            e.HasIndex(x => x.SessionTokenHash).IsUnique();
            e.HasIndex(x => x.ExpiresUtc).HasDatabaseName("ix_admin_sessions_expires");
        });

        modelBuilder.Entity<OAuthClientEntity>(e =>
        {
            e.ToTable("oauth_clients");
            e.HasKey(x => x.ClientId);
            e.Property(x => x.ClientId).HasColumnName("client_id");
            e.Property(x => x.ClientName).HasColumnName("client_name");
            e.Property(x => x.ClientSecretHash).HasColumnName("client_secret_hash");
            e.Property(x => x.ClientSecretFingerprint).HasColumnName("client_secret_fingerprint");
            e.Property(x => x.PreviousSecretHash).HasColumnName("previous_secret_hash");
            e.Property(x => x.PreviousSecretFingerprint).HasColumnName("previous_secret_fingerprint");
            e.Property(x => x.PreviousSecretExpiresUtc).HasColumnName("previous_secret_expires_utc");
            e.Property(x => x.AllowedScopes).HasColumnName("allowed_scopes");
            e.Property(x => x.Enabled).HasColumnName("enabled").HasConversion<int>();
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.UpdatedUtc).HasColumnName("updated_utc");
            e.Property(x => x.LastUsedUtc).HasColumnName("last_used_utc");
        });

        modelBuilder.Entity<OAuthConsentRequestEntity>(e =>
        {
            e.ToTable("oauth_consent_requests");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ClientId).HasColumnName("client_id");
            e.Property(x => x.RedirectUri).HasColumnName("redirect_uri");
            e.Property(x => x.Scope).HasColumnName("scope");
            e.Property(x => x.State).HasColumnName("state");
            e.Property(x => x.CodeChallenge).HasColumnName("code_challenge");
            e.Property(x => x.CodeChallengeMethod).HasColumnName("code_challenge_method");
            e.Property(x => x.PollTokenHash).HasColumnName("poll_token_hash");
            e.Property(x => x.Status).HasColumnName("status");
            e.Property(x => x.SourceIp).HasColumnName("source_ip");
            e.Property(x => x.UserAgent).HasColumnName("user_agent");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.DecidedUtc).HasColumnName("decided_utc");
            e.Property(x => x.DecisionReason).HasColumnName("decision_reason");
            e.HasIndex(x => new { x.Status, x.ExpiresUtc }).HasDatabaseName("ix_oauth_consent_requests_status_exp");
        });

        modelBuilder.Entity<OAuthAuthCodeEntity>(e =>
        {
            e.ToTable("oauth_auth_codes");
            e.HasKey(x => x.CodeHash);
            e.Property(x => x.CodeHash).HasColumnName("code_hash");
            e.Property(x => x.ConsentRequestId).HasColumnName("consent_request_id");
            e.Property(x => x.ClientId).HasColumnName("client_id");
            e.Property(x => x.RedirectUri).HasColumnName("redirect_uri");
            e.Property(x => x.Scope).HasColumnName("scope");
            e.Property(x => x.CodeChallenge).HasColumnName("code_challenge");
            e.Property(x => x.CodeChallengeMethod).HasColumnName("code_challenge_method");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.ConsumedUtc).HasColumnName("consumed_utc");
            e.HasIndex(x => x.ExpiresUtc).HasDatabaseName("ix_oauth_auth_codes_expires");
        });

        modelBuilder.Entity<OAuthRefreshTokenEntity>(e =>
        {
            e.ToTable("oauth_refresh_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FamilyId).HasColumnName("family_id");
            e.Property(x => x.ClientId).HasColumnName("client_id");
            e.Property(x => x.ClientLabel).HasColumnName("client_label");
            e.Property(x => x.TokenHash).HasColumnName("token_hash");
            e.Property(x => x.TokenFingerprint).HasColumnName("token_fingerprint");
            e.Property(x => x.Scope).HasColumnName("scope");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.LastUsedUtc).HasColumnName("last_used_utc");
            e.Property(x => x.RotatedUtc).HasColumnName("rotated_utc");
            e.Property(x => x.ReplacedById).HasColumnName("replaced_by_id");
            e.Property(x => x.RevokedUtc).HasColumnName("revoked_utc");
            e.Property(x => x.RevokeReason).HasColumnName("revoke_reason");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.FamilyId).HasDatabaseName("ix_oauth_refresh_tokens_family");
            e.HasIndex(x => new { x.ClientId, x.ExpiresUtc }).HasDatabaseName("ix_oauth_refresh_tokens_client_exp");
        });

        modelBuilder.Entity<OAuthAccessTokenEntity>(e =>
        {
            e.ToTable("oauth_access_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.FamilyId).HasColumnName("family_id");
            e.Property(x => x.ClientId).HasColumnName("client_id");
            e.Property(x => x.ClientLabel).HasColumnName("client_label");
            e.Property(x => x.TokenHash).HasColumnName("token_hash");
            e.Property(x => x.TokenFingerprint).HasColumnName("token_fingerprint");
            e.Property(x => x.Scope).HasColumnName("scope");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.LastUsedUtc).HasColumnName("last_used_utc");
            e.Property(x => x.RevokedUtc).HasColumnName("revoked_utc");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.FamilyId).HasDatabaseName("ix_oauth_access_tokens_family");
            e.HasIndex(x => x.ExpiresUtc).HasDatabaseName("ix_oauth_access_tokens_expires");
        });

        modelBuilder.Entity<PersonalAccessTokenEntity>(e =>
        {
            e.ToTable("personal_access_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Label).HasColumnName("label");
            e.Property(x => x.TokenHash).HasColumnName("token_hash");
            e.Property(x => x.TokenFingerprint).HasColumnName("token_fingerprint");
            e.Property(x => x.Scope).HasColumnName("scope");
            e.Property(x => x.CreatedUtc).HasColumnName("created_utc");
            e.Property(x => x.ExpiresUtc).HasColumnName("expires_utc");
            e.Property(x => x.LastUsedUtc).HasColumnName("last_used_utc");
            e.Property(x => x.RevokedUtc).HasColumnName("revoked_utc");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.RevokedUtc, x.ExpiresUtc }).HasDatabaseName("ix_personal_access_tokens_revoked_exp");
        });

        modelBuilder.Entity<McpAuditLogEntity>(e =>
        {
            e.ToTable("mcp_audit_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TimestampUtc).HasColumnName("timestamp_utc");
            e.Property(x => x.ClientLabel).HasColumnName("client_label");
            e.Property(x => x.Category).HasColumnName("category");
            e.Property(x => x.Action).HasColumnName("action");
            e.Property(x => x.Outcome).HasColumnName("outcome");
            e.Property(x => x.LatencyMs).HasColumnName("latency_ms");
            e.Property(x => x.Detail).HasColumnName("detail");
            e.Property(x => x.RequestId).HasColumnName("request_id");
            e.Property(x => x.SourceIp).HasColumnName("source_ip");
            e.HasIndex(x => x.TimestampUtc).HasDatabaseName("ix_mcp_audit_logs_ts");
            e.HasIndex(x => new { x.Category, x.TimestampUtc }).HasDatabaseName("ix_mcp_audit_logs_category_ts");
            e.HasIndex(x => new { x.Outcome, x.TimestampUtc }).HasDatabaseName("ix_mcp_audit_logs_outcome_ts");
        });
    }

    private sealed class UtcIsoDateTimeConverter() : ValueConverter<DateTime, string>(
        v => v.ToUniversalTime().ToString(UtcFormat, CultureInfo.InvariantCulture),
        v => DateTime.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal));

    private sealed class NullableUtcIsoDateTimeConverter() : ValueConverter<DateTime?, string?>(
        v => v.HasValue ? v.Value.ToUniversalTime().ToString(UtcFormat, CultureInfo.InvariantCulture) : null,
        v => string.IsNullOrWhiteSpace(v)
            ? null
            : DateTime.Parse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal));
}
