-- Vaultra MCP — Control Plane SQLite DB-First Initial Schema (v1)
-- Idempotent bootstrap script executed by DbFirstSchemaInitializer on startup.
-- Connection-level pragmas MUST execute outside an explicit transaction.

PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA busy_timeout = 5000;
PRAGMA foreign_keys = ON;

BEGIN IMMEDIATE;

-- 1. Runtime application settings & security toggles (e.g., allow_remote_delete)
CREATE TABLE IF NOT EXISTS app_settings (
    key TEXT PRIMARY KEY NOT NULL,
    value TEXT NOT NULL,
    updated_utc TEXT NOT NULL
);

-- 2. Admin Dashboard cookie sessions (hashed opaque token only)
CREATE TABLE IF NOT EXISTS admin_sessions (
    id TEXT PRIMARY KEY NOT NULL,
    session_token_hash TEXT NOT NULL UNIQUE,
    client_ip TEXT NOT NULL DEFAULT '',
    user_agent TEXT NOT NULL DEFAULT '',
    created_utc TEXT NOT NULL,
    expires_utc TEXT NOT NULL,
    last_seen_utc TEXT NULL,
    revoked_utc TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_admin_sessions_expires
    ON admin_sessions (expires_utc);

-- 3. OAuth 2.1 registered clients (supports secret rotation with optional grace window)
CREATE TABLE IF NOT EXISTS oauth_clients (
    client_id TEXT PRIMARY KEY NOT NULL,
    client_name TEXT NOT NULL,
    client_secret_hash TEXT NOT NULL,
    client_secret_fingerprint TEXT NOT NULL,
    previous_secret_hash TEXT NULL,
    previous_secret_fingerprint TEXT NULL,
    previous_secret_expires_utc TEXT NULL,
    allowed_scopes TEXT NOT NULL DEFAULT 'mcp:tools',
    enabled INTEGER NOT NULL DEFAULT 1 CHECK (enabled IN (0, 1)),
    created_utc TEXT NOT NULL,
    updated_utc TEXT NOT NULL,
    last_used_utc TEXT NULL
);

-- 4. OAuth 2.1 authorization consent requests (Passphrase / Dashboard live approval)
CREATE TABLE IF NOT EXISTS oauth_consent_requests (
    id TEXT PRIMARY KEY NOT NULL,
    client_id TEXT NOT NULL REFERENCES oauth_clients(client_id) ON DELETE CASCADE,
    redirect_uri TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'mcp:tools',
    state TEXT NULL,
    code_challenge TEXT NOT NULL,
    code_challenge_method TEXT NOT NULL DEFAULT 'S256' CHECK (code_challenge_method = 'S256'),
    poll_token_hash TEXT NULL,
    status TEXT NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'approved', 'denied', 'expired')),
    source_ip TEXT NOT NULL DEFAULT '',
    user_agent TEXT NOT NULL DEFAULT '',
    created_utc TEXT NOT NULL,
    expires_utc TEXT NOT NULL,
    decided_utc TEXT NULL,
    decision_reason TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_oauth_consent_requests_status_exp
    ON oauth_consent_requests (status, expires_utc);

-- 5. Single-use OAuth 2.1 authorization codes (vlt_code_*, 60s TTL, SHA-256 hash only)
CREATE TABLE IF NOT EXISTS oauth_auth_codes (
    code_hash TEXT PRIMARY KEY NOT NULL,
    consent_request_id TEXT NULL REFERENCES oauth_consent_requests(id) ON DELETE SET NULL,
    client_id TEXT NOT NULL REFERENCES oauth_clients(client_id) ON DELETE CASCADE,
    redirect_uri TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'mcp:tools',
    code_challenge TEXT NOT NULL,
    code_challenge_method TEXT NOT NULL DEFAULT 'S256' CHECK (code_challenge_method = 'S256'),
    created_utc TEXT NOT NULL,
    expires_utc TEXT NOT NULL,
    consumed_utc TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_oauth_auth_codes_expires
    ON oauth_auth_codes (expires_utc);

-- 6. Rotating OAuth 2.1 refresh tokens (vlt_rt_*, 30d TTL, family_id replay detection)
CREATE TABLE IF NOT EXISTS oauth_refresh_tokens (
    id TEXT PRIMARY KEY NOT NULL,
    family_id TEXT NOT NULL,
    client_id TEXT NOT NULL REFERENCES oauth_clients(client_id) ON DELETE CASCADE,
    client_label TEXT NOT NULL DEFAULT 'OAuth 2.1 Client',
    token_hash TEXT NOT NULL UNIQUE,
    token_fingerprint TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'mcp:tools',
    created_utc TEXT NOT NULL,
    expires_utc TEXT NOT NULL,
    last_used_utc TEXT NULL,
    rotated_utc TEXT NULL,
    replaced_by_id TEXT NULL REFERENCES oauth_refresh_tokens(id) ON DELETE SET NULL,
    revoked_utc TEXT NULL,
    revoke_reason TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_oauth_refresh_tokens_family
    ON oauth_refresh_tokens (family_id);
CREATE INDEX IF NOT EXISTS ix_oauth_refresh_tokens_client_exp
    ON oauth_refresh_tokens (client_id, expires_utc);

-- 7. OAuth 2.1 access tokens (vlt_at_*, 24h TTL, linked to refresh family_id)
CREATE TABLE IF NOT EXISTS oauth_access_tokens (
    id TEXT PRIMARY KEY NOT NULL,
    family_id TEXT NOT NULL,
    client_id TEXT NOT NULL REFERENCES oauth_clients(client_id) ON DELETE CASCADE,
    client_label TEXT NOT NULL DEFAULT 'OAuth 2.1 Client',
    token_hash TEXT NOT NULL UNIQUE,
    token_fingerprint TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'mcp:tools',
    created_utc TEXT NOT NULL,
    expires_utc TEXT NOT NULL,
    last_used_utc TEXT NULL,
    revoked_utc TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_oauth_access_tokens_family
    ON oauth_access_tokens (family_id);
CREATE INDEX IF NOT EXISTS ix_oauth_access_tokens_expires
    ON oauth_access_tokens (expires_utc);

-- 8. Static Bearer Personal Access Tokens (vlt_live_* / configurable legacy prefixes, SHA-256 hash only)
CREATE TABLE IF NOT EXISTS personal_access_tokens (
    id TEXT PRIMARY KEY NOT NULL,
    label TEXT NOT NULL,
    token_hash TEXT NOT NULL UNIQUE,
    token_fingerprint TEXT NOT NULL,
    scope TEXT NOT NULL DEFAULT 'mcp:tools',
    created_utc TEXT NOT NULL,
    expires_utc TEXT NULL,
    last_used_utc TEXT NULL,
    revoked_utc TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_personal_access_tokens_revoked_exp
    ON personal_access_tokens (revoked_utc, expires_utc);

-- 9. Security-sanitized audit logs (MCP tools, OAuth events, Admin actions, Mirror syncs, Denied/Blocked)
CREATE TABLE IF NOT EXISTS mcp_audit_logs (
    id TEXT PRIMARY KEY NOT NULL,
    timestamp_utc TEXT NOT NULL,
    client_label TEXT NOT NULL,
    category TEXT NOT NULL CHECK (category IN ('MCP Tools', 'OAuth', 'Admin', 'Mirror', 'Denied/Error')),
    action TEXT NOT NULL,
    outcome TEXT NOT NULL CHECK (outcome IN ('Success', 'Pending', 'Denied', 'Blocked', 'Revoked', 'Error')),
    latency_ms INTEGER NOT NULL DEFAULT 0 CHECK (latency_ms >= 0),
    detail TEXT NOT NULL,
    request_id TEXT NULL,
    source_ip TEXT NULL
);

CREATE INDEX IF NOT EXISTS ix_mcp_audit_logs_ts
    ON mcp_audit_logs (timestamp_utc DESC);
CREATE INDEX IF NOT EXISTS ix_mcp_audit_logs_category_ts
    ON mcp_audit_logs (category, timestamp_utc DESC);
CREATE INDEX IF NOT EXISTS ix_mcp_audit_logs_outcome_ts
    ON mcp_audit_logs (outcome, timestamp_utc DESC);

-- Idempotent default security settings
INSERT OR IGNORE INTO app_settings (key, value, updated_utc)
VALUES ('allow_remote_delete', 'false', strftime('%Y-%m-%dT%H:%M:%SZ', 'now'));

PRAGMA user_version = 1;

COMMIT;
