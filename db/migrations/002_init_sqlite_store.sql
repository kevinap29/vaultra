-- Vaultra MCP — Built-In SQLite Memory Store DB-First Initial Schema (v1)
-- Supports zero-dependency Hybrid Search (FTS5 BM25 + float32 BLOB vector cosine RRF)
-- and lightweight directed memory links.
-- Connection-level pragmas MUST execute outside an explicit transaction.
--
-- IMPORTANT (FTS5 + FK Upsert Rule):
-- Always upsert into `memories` via `INSERT INTO memories (...) VALUES (...)
-- ON CONFLICT (namespace, id) DO UPDATE SET ...` rather than `INSERT OR REPLACE`.
-- `INSERT OR REPLACE` deletes and re-inserts the row, which triggers `ON DELETE CASCADE`
-- on `memory_vectors`/`memory_links` and skips `memories_ad` unless `recursive_triggers=ON`.

PRAGMA journal_mode = WAL;
PRAGMA synchronous = NORMAL;
PRAGMA busy_timeout = 5000;
PRAGMA foreign_keys = ON;

BEGIN IMMEDIATE;

-- 1. Primary memory documents & structured metadata
CREATE TABLE IF NOT EXISTS memories (
    rowid_key INTEGER PRIMARY KEY AUTOINCREMENT,
    namespace TEXT NOT NULL DEFAULT 'default',
    id TEXT NOT NULL,
    document TEXT NOT NULL,
    category TEXT NOT NULL,
    repo_name TEXT NOT NULL DEFAULT 'global',
    subdir TEXT NOT NULL DEFAULT '.',
    tags_json TEXT NOT NULL DEFAULT '[]',
    tags_text TEXT NOT NULL DEFAULT '',
    topic_key TEXT NULL,
    links_json TEXT NOT NULL DEFAULT '[]',
    git_tree_hash TEXT NULL,
    blueprint_fingerprint TEXT NULL,
    stored_at INTEGER NOT NULL,
    stored_by TEXT NOT NULL DEFAULT 'vaultra',
    updated_utc TEXT NOT NULL,
    UNIQUE (namespace, id)
);

CREATE INDEX IF NOT EXISTS ix_memories_ns_stored_id
    ON memories (namespace, stored_at DESC, id);
CREATE INDEX IF NOT EXISTS ix_memories_ns_category_repo
    ON memories (namespace, category, repo_name);
CREATE INDEX IF NOT EXISTS ix_memories_ns_repo
    ON memories (namespace, repo_name);
CREATE INDEX IF NOT EXISTS ix_memories_ns_topic_key
    ON memories (namespace, topic_key);

-- 2. External-content FTS5 full-text index (join via memories.rowid_key = memories_fts.rowid)
CREATE VIRTUAL TABLE IF NOT EXISTS memories_fts USING fts5(
    document,
    category,
    repo_name,
    tags_text,
    topic_key,
    content='memories',
    content_rowid='rowid_key',
    tokenize='porter unicode61'
);

-- Keep memories_fts synchronized on INSERT, DELETE, and indexed-column UPDATE
CREATE TRIGGER IF NOT EXISTS memories_ai
AFTER INSERT ON memories
BEGIN
    INSERT INTO memories_fts(rowid, document, category, repo_name, tags_text, topic_key)
    VALUES (new.rowid_key, new.document, new.category, new.repo_name, new.tags_text, new.topic_key);
END;

CREATE TRIGGER IF NOT EXISTS memories_ad
AFTER DELETE ON memories
BEGIN
    INSERT INTO memories_fts(memories_fts, rowid, document, category, repo_name, tags_text, topic_key)
    VALUES ('delete', old.rowid_key, old.document, old.category, old.repo_name, old.tags_text, old.topic_key);
END;

CREATE TRIGGER IF NOT EXISTS memories_au
AFTER UPDATE ON memories
WHEN old.rowid_key IS NOT new.rowid_key
  OR old.document IS NOT new.document
  OR old.category IS NOT new.category
  OR old.repo_name IS NOT new.repo_name
  OR old.tags_text IS NOT new.tags_text
  OR old.topic_key IS NOT new.topic_key
BEGIN
    INSERT INTO memories_fts(memories_fts, rowid, document, category, repo_name, tags_text, topic_key)
    VALUES ('delete', old.rowid_key, old.document, old.category, old.repo_name, old.tags_text, old.topic_key);
    INSERT INTO memories_fts(rowid, document, category, repo_name, tags_text, topic_key)
    VALUES (new.rowid_key, new.document, new.category, new.repo_name, new.tags_text, new.topic_key);
END;

-- 3. Dense embedding vectors stored as packed little-endian IEEE-754 float32 BLOBs
CREATE TABLE IF NOT EXISTS memory_vectors (
    namespace TEXT NOT NULL,
    memory_id TEXT NOT NULL,
    model_name TEXT NOT NULL,
    dimensions INTEGER NOT NULL CHECK (dimensions > 0),
    vector_blob BLOB NOT NULL,
    updated_utc TEXT NOT NULL,
    PRIMARY KEY (namespace, memory_id),
    FOREIGN KEY (namespace, memory_id) REFERENCES memories(namespace, id) ON DELETE CASCADE
);

-- 4. Lightweight directed memory graph links (outgoing via PK, backlinks via ix_memory_links_target)
CREATE TABLE IF NOT EXISTS memory_links (
    namespace TEXT NOT NULL,
    source_id TEXT NOT NULL,
    target_key TEXT NOT NULL,
    relation_type TEXT NOT NULL DEFAULT 'links_to',
    created_utc TEXT NOT NULL,
    PRIMARY KEY (namespace, source_id, target_key, relation_type),
    FOREIGN KEY (namespace, source_id) REFERENCES memories(namespace, id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_memory_links_target
    ON memory_links (namespace, target_key);

PRAGMA user_version = 1;

COMMIT;
