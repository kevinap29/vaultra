---
slug: mcp-clients
group: clients-migration
title: Connecting AI Clients
lead: Copy-paste MCP client configurations for Claude Desktop, Cursor, Windsurf, Antigravity IDE, VS Code GitHub Copilot, OpenAI Codex CLI, and Gemini Web OAuth 2.1.
keywords:
  - mcp clients
  - claude desktop
  - cursor
  - windsurf
  - antigravity
  - vscode copilot
  - codex
  - gemini web
headings:
  - id: choosing-a-transport
    text: Choosing Local stdio vs Remote Streamable HTTP
    level: 2
  - id: claude-desktop
    text: Claude Desktop (Local stdio)
    level: 2
  - id: cursor-and-windsurf
    text: Cursor & Windsurf (stdio or Remote HTTP)
    level: 2
  - id: antigravity-ide
    text: Antigravity IDE (Remote HTTP PAT)
    level: 2
  - id: vscode-copilot
    text: VS Code GitHub Copilot
    level: 2
  - id: openai-codex
    text: OpenAI Codex CLI
    level: 2
  - id: gemini-web-oauth
    text: Gemini Web Custom MCP Connector (OAuth 2.1 + PKCE S256)
    level: 2
  - id: pairing-with-haspra
    text: Pairing with Haspra MCP (Local Workspace + Memory)
    level: 2
  - id: pairing-with-muara
    text: Pairing with Muara Gateway (Unified MCP Proxy)
    level: 2
  - id: verify-connection
    text: Verifying Client Connectivity
    level: 2
---

## Choosing Local stdio vs Remote Streamable HTTP {#choosing-a-transport}

Every Vaultra MCP deployment supports both local and remote AI clients:

- **Use `--stdio`** when your AI client runs on the same machine as your vault. No ports are opened, no OAuth/PAT token is needed, and all diagnostics are routed strictly to `stderr` so `stdout` stays clean JSON-RPC.
- **Use Streamable HTTP (`/mcp`)** when sharing one persistent memory vault across multiple devices, IDEs, containers, or hosted web agents like Gemini Web. Authenticate with either a **Static Bearer PAT (`vlt_live_*`)** or **Built-in OAuth 2.1 + PKCE (`S256`)**.

> **Tip:** Open **Dashboard → Providers & Setup** to copy pre-filled snippets that automatically include your live `Vaultra.PublicBaseUrl` and `TokenPrefix`.

## Claude Desktop (Local stdio) {#claude-desktop}

Locate your `claude_desktop_config.json`:

- **Windows:** `%APPDATA%\Claude\claude_desktop_config.json`
- **macOS:** `~/Library/Application Support/Claude/claude_desktop_config.json`
- **Linux:** `~/.config/Claude/claude_desktop_config.json`

Add Vaultra MCP under `mcpServers`:

```json
{
  "mcpServers": {
    "vaultra": {
      "command": "vaultra",
      "args": ["--stdio", "--config", "/absolute/path/to/vaultra.json"]
    }
  }
}
```

> **Note:** On Windows, use escaped backslashes or forward slashes in JSON paths (for example `"C:/Users/you/vaultra/vaultra.json"`). If Claude Desktop does not inherit your User `PATH`, specify the full binary path (`%LOCALAPPDATA%\Vaultra\bin\vaultra.exe` or `~/.local/bin/vaultra`).

Restart Claude Desktop completely (quit from the system tray/menu bar) after saving the file.

## Cursor & Windsurf (stdio or Remote HTTP) {#cursor-and-windsurf}

Edit `.cursor/mcp.json` (project-scoped) or `~/.cursor/mcp.json` (global), or `~/.codeium/windsurf/mcp_config.json` for Windsurf.

**Option A — Local `--stdio`:**

```json
{
  "mcpServers": {
    "vaultra": {
      "command": "vaultra",
      "args": ["--stdio", "--config", "/absolute/path/to/vaultra.json"]
    }
  }
}
```

**Option B — Remote Streamable HTTP with Static PAT:**

First mint a PAT under **Dashboard → Auth & Connectors → Personal Access Tokens**, then configure:

```json
{
  "mcpServers": {
    "vaultra": {
      "url": "https://memory.yourdomain.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<YOUR_PAT>"
      }
    }
  }
}
```

## Antigravity IDE (Remote HTTP PAT) {#antigravity-ide}

In Antigravity's MCP configuration file (`mcp_config.json`), use `serverUrl` with your Static Bearer PAT:

```json
{
  "mcpServers": {
    "vaultra": {
      "serverUrl": "https://memory.yourdomain.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<YOUR_PAT>"
      }
    }
  }
}
```

If you are migrating from `central-memory-mcp` and still have existing `cmm_live_*` tokens deployed across workstations, add `cmm_live_` to `Vaultra__Auth__AcceptedPatPrefixes` so Antigravity continues authenticating while you rotate tokens.

## VS Code GitHub Copilot {#vscode-copilot}

Create or update `.vscode/mcp.json` in your workspace (or user settings) using VS Code's `servers` schema:

**Local `--stdio`:**

```json
{
  "servers": {
    "vaultra": {
      "type": "stdio",
      "command": "vaultra",
      "args": ["--stdio", "--config", "/absolute/path/to/vaultra.json"]
    }
  }
}
```

**Remote Streamable HTTP (with interactive secret prompt so PATs stay out of Git):**

```json
{
  "inputs": [
    {
      "id": "vaultra_pat",
      "type": "promptString",
      "description": "Vaultra MCP Personal Access Token (vlt_live_...)",
      "password": true
    }
  ],
  "servers": {
    "vaultra": {
      "type": "http",
      "url": "https://memory.yourdomain.com/mcp",
      "headers": {
        "Authorization": "Bearer ${input:vaultra_pat}"
      }
    }
  }
}
```

## OpenAI Codex CLI {#openai-codex}

Configure Vaultra in `~/.codex/config.toml`:

**Local `--stdio`:**

```toml
[mcp_servers.vaultra]
command = "vaultra"
args = ["--stdio", "--config", "/absolute/path/to/vaultra.json"]
```

**Remote Streamable HTTP (using an environment variable for the bearer token):**

```toml
[mcp_servers.vaultra]
url = "https://memory.yourdomain.com/mcp"
bearer_token_env_var = "VAULTRA_PAT"
```

Export `VAULTRA_PAT="vlt_live_<YOUR_PAT>"` in your shell before running `codex`.

## Gemini Web Custom MCP Connector (OAuth 2.1 + PKCE S256) {#gemini-web-oauth}

Vaultra MCP implements Dual RFC 9728 + RFC 8414 discovery and OAuth 2.1 Authorization Code + PKCE (`S256`) natively for **Gemini Web**:

1. Ensure Vaultra is reachable over HTTPS (via Cloudflare Tunnel, Caddy, or Nginx) with `Vaultra__PublicBaseUrl=https://memory.yourdomain.com` and `Vaultra__TrustProxyHeaders=true`.
2. Open `https://memory.yourdomain.com/dashboard` and sign in with your Owner Passphrase.
3. Navigate to **Auth & Connectors** and copy:
   - **MCP Server URL:** `https://memory.yourdomain.com/mcp`
   - **Client ID:** `vlt_client_...`
   - Click **Rotate Secret** (`grace_10m`) and copy the one-time **Client Secret** (`vlt_sec_...`).
4. In **Gemini Web → Settings → Connectors → Add Custom MCP Connector**, paste the MCP Server URL, Client ID, and Client Secret, then click **Connect**.
5. Gemini redirects your browser to `https://memory.yourdomain.com/oauth/authorize`.
   - Because admin cookies enforce `SameSite=Strict`, cross-site navigation from Google does not attach the Dashboard cookie automatically. You can either enter your Owner Passphrase right on the consent screen **or** keep the Dashboard open in another tab and click **Approve** on the live SSE consent banner.
6. Once approved, Gemini exchanges the authorization code + PKCE verifier at `/oauth/token` and persists rotating refresh tokens (`vlt_rt_*`) automatically.

> **Security:** By default, `Vaultra.Auth.AllowedRedirectUriPatterns` allows `https://*.google.com/*` plus loopback callbacks (`http://127.0.0.1:*/*`, `http://localhost:*/*`, `http://[::1]:*/*`). If you connect another web OAuth client, add its exact origin pattern in `vaultra.json`.

## Pairing with Haspra MCP (Local Workspace + Memory) {#pairing-with-haspra}

Pair **Vaultra MCP** with **[Haspra MCP](https://kevinap29.github.io/haspra/)** (local `.NET 10` workspace MCP bridge with 5-Gate security and Built-In SDLC Pack) in the same client config so agents automatically query Vaultra (`memory_search`) during discovery and persist architectural decisions (`memory_store`) after verification:

```json
{
  "mcpServers": {
    "haspra": {
      "serverUrl": "http://127.0.0.1:5100/mcp",
      "headers": {
        "Authorization": "Bearer haspra_live_<YOUR_HASPRA_PAT>"
      }
    },
    "vaultra": {
      "serverUrl": "https://memory.yourdomain.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<YOUR_VAULTRA_PAT>"
      }
    }
  }
}
```

Keep the server key named `"vaultra"` for automatic detection by Haspra's Built-In SDLC Pack. Vaultra's `SecretGuard` blocks `haspra_*` and `mur_*` tokens automatically, while Haspra's `OutputRedactor` scrubs `vlt_*` tokens from command and file outputs.

## Pairing with Muara Gateway (Unified MCP Proxy) {#pairing-with-muara}

Vaultra works out of the box as a Streamable HTTP upstream behind **[Muara Gateway](https://github.com/kevinap29/muara)** (`Stateless = true`, PAT Bearer authentication, and absent `Origin` allowed for server-to-server requests). Vaultra's `SecretGuard` and log redactor automatically block and scrub Muara's `mur_{live,at,rt,sec,code,sess,poll}_*` tokens.

* **Native (`systemd`) or Docker `network_mode: host`:** Point Muara's upstream URL to `http://127.0.0.1:8101/mcp` (or your public HTTPS domain). Vaultra's default `AllowedHosts` (`localhost;127.0.0.1`) works with zero extra host configuration.
* **Docker Compose bridge mode:** If Muara calls Vaultra via `http://host.docker.internal:8101/mcp`, add `host.docker.internal` to Vaultra's `AllowedHosts` (for example `AllowedHosts=localhost;127.0.0.1;host.docker.internal`) so ASP.NET Core Host Filtering accepts the bridged request.

## Verifying Client Connectivity {#verify-connection}

After connecting any AI client, run a quick end-to-end check by prompting your agent:

1. *"Call `memory_status` and tell me which storage and embedding provider Vaultra is using."*
2. *"Store a test note in category `note` for repo `demo` using `memory_store`."*
3. *"Search for that test note using `memory_search`."*

For remote HTTP setups, open **Dashboard → Audit Log** and verify that each call appears with outcome `Success` and the expected client label (for example your PAT label or OAuth connector name).
