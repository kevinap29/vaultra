-- Vaultra MCP — Obsidian / Markdown Primary Store Sidecar Index Schema (v1)
-- Tracks incremental file hashes, parsed frontmatter metadata, FTS5 lexical index,
-- and cached embedding vectors for Markdown vaults (`VaultraMcp.Providers.Obsidian`).
-- Connection-level pragmas MUST execute outside an explicit transaction.
--
-- IMPORTANT (FTS5 + FK Upsert Rule):
-- Always upsert into `obsidian_files` via `INSERT INTO obsidian_files (...) VALUES (...)
-- ON CONFLICT (relative_path) DO UPDATE SET ...` rather than `INSERT OR REPLACE`.
-- Delete removed/renamed paths before upserting new paths to avoid `(namespace, memory_id)`
-- unique collisions on vault file renames and to keep `obsidian_fts` and `obsidian_vectors` intact.

PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA busy_timeout = 5000;
PRAGMA foreign_keys = ON;

BEGIN IMMEDIATE;

-- 1. Indexed Markdown / Obsidian vault files & parsed frontmatter metadata
CREATE TABLE IF NOT EXISTS obsidian_files (
    rowid_key INTEGER PRIMARY KEY AUTOINCREMENT,
    relative_path TEXT NOT NULL UNIQUE,
    namespace TEXT NOT NULL DEFAULT 'default',
    memory_id TEXT NOT NULL,
    content_sha256 TEXT NOT NULL,
    file_mtime_unix INTEGER NOT NULL,
    document TEXT NOT NULL,
    category TEXT NOT NULL DEFAULT 'note',
    repo_name TEXT NOT NULL DEFAULT 'global',
    subdir TEXT NOT NULL DEFAULT '.',
    tags_json TEXT NOT NULL DEFAULT '[]',
    tags_text TEXT NOT NULL DEFAULT '',
    topic_key TEXT NULL,
    links_json TEXT NOT NULL DEFAULT '[]',
    stored_at INTEGER NOT NULL,
    stored_by TEXT NOT NULL DEFAULT 'obsidian',
    indexed_utc TEXT NOT NULL,
    UNIQUE (namespace, memory_id)
);

CREATE INDEX IF NOT EXISTS ix_obsidian_files_ns_stored_id
    ON obsidian_files (namespace, stored_at DESC, memory_id);
CREATE INDEX IF NOT EXISTS ix_obsidian_files_ns_category_repo
    ON obsidian_files (namespace, category, repo_name);
CREATE INDEX IF NOT EXISTS ix_obsidian_files_memory_id
    ON obsidian_files (memory_id);

-- 2. External-content FTS5 full-text index (join via obsidian_files.rowid_key = obsidian_fts.rowid)
CREATE VIRTUAL TABLE IF NOT EXISTS obsidian_fts USING fts5(
    document,
    category,
    repo_name,
    tags_text,
    topic_key,
    relative_path,
    content='obsidian_files',
    content_rowid='rowid_key',
    tokenize='porter unicode61'
);

-- Keep obsidian_fts synchronized on INSERT, DELETE, and indexed-column UPDATE
CREATE TRIGGER IF NOT EXISTS obsidian_files_ai
AFTER INSERT ON obsidian_files
BEGIN
    INSERT INTO obsidian_fts(rowid, document, category, repo_name, tags_text, topic_key, relative_path)
    VALUES (new.rowid_key, new.document, new.category, new.repo_name, new.tags_text, new.topic_key, new.relative_path);
END;

CREATE TRIGGER IF NOT EXISTS obsidian_files_ad
AFTER DELETE ON obsidian_files
BEGIN
    INSERT INTO obsidian_fts(obsidian_fts, rowid, document, category, repo_name, tags_text, topic_key, relative_path)
    VALUES ('delete', old.rowid_key, old.document, old.category, old.repo_name, old.tags_text, old.topic_key, old.relative_path);
END;

CREATE TRIGGER IF NOT EXISTS obsidian_files_au
AFTER UPDATE ON obsidian_files
WHEN old.rowid_key IS NOT new.rowid_key
  OR old.document IS NOT new.document
  OR old.category IS NOT new.category
  OR old.repo_name IS NOT new.repo_name
  OR old.tags_text IS NOT new.tags_text
  OR old.topic_key IS NOT new.topic_key
  OR old.relative_path IS NOT new.relative_path
BEGIN
    INSERT INTO obsidian_fts(obsidian_fts, rowid, document, category, repo_name, tags_text, topic_key, relative_path)
    VALUES ('delete', old.rowid_key, old.document, old.category, old.repo_name, old.tags_text, old.topic_key, old.relative_path);
    INSERT INTO obsidian_fts(rowid, document, category, repo_name, tags_text, topic_key, relative_path)
    VALUES (new.rowid_key, new.document, new.category, new.repo_name, new.tags_text, new.topic_key, new.relative_path);
END;

-- 3. Cached dense embedding vectors keyed by vault relative_path
CREATE TABLE IF NOT EXISTS obsidian_vectors (
    relative_path TEXT PRIMARY KEY NOT NULL,
    model_name TEXT NOT NULL,
    dimensions INTEGER NOT NULL CHECK (dimensions > 0),
    vector_blob BLOB NOT NULL,
    updated_utc TEXT NOT NULL,
    FOREIGN KEY (relative_path) REFERENCES obsidian_files(relative_path) ON DELETE CASCADE ON UPDATE CASCADE
);

PRAGMA user_version = 1;

COMMIT;
