# Migrating from `central-memory-mcp` to Vaultra MCP

Vaultra MCP includes a first-class **`legacy-qdrant-flat`** compatibility profile so existing `central-memory-mcp` deployments (`agent_hub_memory`) can migrate with **zero re-embedding** and **zero broken tokens**.

---

## What Remains 100% Compatible

1. **Vector Space Parity (`BAAI/bge-small-en-v1.5` INT8):**
   - Exact same `Qdrant/bge-small-en-v1.5-onnx-q` (`model_optimized.onnx`) + `vocab.txt` SHA-256 digests.
   - Identical CLS pooling (index `0`) + L2 normalization, `MaxSequenceLength = 512`, empty query/document prefixes, and unnamed 384d Cosine vectors.
2. **Flat Payload & Deduplication Parity:**
   - Identical RFC 4122 UUIDv5 seed calculation (`topic_key` / `blueprint` / content).
   - Identical flat payload keys (`document`, `category`, `repo_name`, `subdir`, `git_tree_hash`, `blueprint_fingerprint`, `tags`, `topic_key`, `stored_at`, `stored_by`) plus legacy nested `metadata` read fallback.
   - Secondary collections (such as `vps_memory`) remain automatically locked to `browse_only`.
3. **Existing Static Bearer PAT Prefix (`cmm_live_*`):**
   - Add `"cmm_live_"` alongside `"vlt_live_"` in `Vaultra__Auth__AcceptedPatPrefixes` so existing CLI/Antigravity clients keep authenticating while you rotate to `vlt_live_*`.

---

## Step-by-Step Migration Configuration

### 1. Environment Variables (`.env`)

```bash
# Public host & reverse proxy (example: Cloudflare Tunnel)
AllowedHosts=memory.example.com;127.0.0.1;localhost
Vaultra__PublicBaseUrl=https://memory.example.com
Vaultra__ListenHost=127.0.0.1
Vaultra__ListenPort=8100
Vaultra__TrustProxyHeaders=true
Vaultra__TrustCloudflareHeaders=true

# Qdrant legacy-qdrant-flat compatibility mode
Vaultra__Storage__Provider=qdrant
Vaultra__Storage__DefaultNamespace=agent_hub_memory
Vaultra__Storage__Qdrant__Url=http://127.0.0.1:6333
Vaultra__Storage__Qdrant__ApiKey=<YOUR_QDRANT_API_KEY>
Vaultra__Storage__Qdrant__PrimaryCollection=agent_hub_memory
Vaultra__Storage__Qdrant__Profile=legacy-qdrant-flat

# Local ONNX INT8 embedding (identical 384d vector space)
Vaultra__Embedding__Provider=onnx
Vaultra__Embedding__Onnx__ModelDir=models/bge-small-en-v1.5-onnx-q

# Auth & seamless PAT prefix transition
Vaultra__Auth__OwnerPassphraseHash=<HASH_FROM_vaultra-mcp_hash-passphrase>
Vaultra__Auth__AcceptedPatPrefixes__0=vlt_live_
Vaultra__Auth__AcceptedPatPrefixes__1=cmm_live_

# Optional: enable One-Way Obsidian Markdown Mirror alongside Qdrant!
# Vaultra__Mirror__Obsidian__Enabled=true
# Vaultra__Mirror__Obsidian__TargetPath=/home/user/vault/VaultraMirror
```

### 2. Provision ONNX Model & Verify Before Cutover

```bash
vaultra-mcp download-model --preset bge-small-en-v1.5 --dir models/bge-small-en-v1.5-onnx-q
vaultra-mcp doctor
```

Confirm `doctor` reports `[PASS]` for:
- `Control Plane SQLite`
- `Storage (qdrant)` showing `agent_hub_memory`
- `Embedding (onnx/BAAI/bge-small-en-v1.5, 384d)`

### 3. Verify Post-Cutover Health & Parity

```bash
curl -fsS http://127.0.0.1:8100/healthz
```

1. Open `/dashboard` and verify **Providers & Setup** shows `Qdrant` with `Legacy Compat` badge and `ONNX` `Ready`.
2. Run a `memory_search` against `agent_hub_memory` and confirm identical point IDs and cosine scores.
3. Re-issue or rotate OAuth 2.1 client secrets for Gemini Web Custom Connector from **Auth & Connectors** (fresh control-plane SQLite DB).
4. *(Optional)* Run `vaultra-mcp mirror-sync --namespace agent_hub_memory` to export your entire Qdrant memory vault into browsable Obsidian `.md` notes with `[[wikilinks]]`.
