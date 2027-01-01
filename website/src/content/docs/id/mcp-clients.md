---
slug: mcp-clients
group: clients-migration
title: Menghubungkan Klien AI
lead: Konfigurasi MCP siap salin untuk Claude Desktop, Cursor, Windsurf, Antigravity IDE, VS Code GitHub Copilot, OpenAI Codex CLI, dan Gemini Web OAuth 2.1.
keywords:
  - klien mcp
  - claude desktop
  - cursor
  - windsurf
  - antigravity
  - vscode copilot
  - codex
  - gemini web
headings:
  - id: choosing-a-transport
    text: Memilih stdio Lokal vs Streamable HTTP Remote
    level: 2
  - id: claude-desktop
    text: Claude Desktop (stdio Lokal)
    level: 2
  - id: cursor-and-windsurf
    text: Cursor & Windsurf (stdio atau Remote HTTP)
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
    text: Pairing dengan Haspra MCP (Workspace Lokal + Memori)
    level: 2
  - id: pairing-with-muara
    text: Pairing dengan Muara Gateway (Proxy MCP Terpadu)
    level: 2
  - id: verify-connection
    text: Verifikasi Koneksi Klien
    level: 2
---

## Memilih stdio Lokal vs Streamable HTTP Remote {#choosing-a-transport}

Setiap instalasi Vaultra MCP mendukung klien AI lokal maupun remote sekaligus:

- **Gunakan `--stdio`** bila klien AI berjalan di komputer yang sama dengan vault kamu. Tidak ada port yang dibuka, tidak perlu token OAuth/PAT, dan semua log diarahkan ketat ke `stderr` agar `stdout` tetap bersih JSON-RPC.
- **Gunakan Streamable HTTP (`/mcp`)** untuk berbagi satu vault memori persisten lintas perangkat, IDE, container, atau web agent seperti Gemini Web. Autentikasi menggunakan **Static Bearer PAT (`vlt_live_*`)** atau **OAuth 2.1 + PKCE (`S256`)** bawaan.

> **Tips:** Buka **Dasbor → Providers & Setup** untuk menyalin snippet siap pakai yang sudah otomatis berisi `Vaultra.PublicBaseUrl` dan `TokenPrefix` server kamu.

## Claude Desktop (stdio Lokal) {#claude-desktop}

Buka file `claude_desktop_config.json` sesuai OS kamu:

- **Windows:** `%APPDATA%\Claude\claude_desktop_config.json`
- **macOS:** `~/Library/Application Support/Claude/claude_desktop_config.json`
- **Linux:** `~/.config/Claude/claude_desktop_config.json`

Tambahkan Vaultra MCP di dalam objek `mcpServers`:

```json
{
  "mcpServers": {
    "vaultra": {
      "command": "vaultra",
      "args": ["--stdio", "--config", "/path/absolut/ke/vaultra.json"]
    }
  }
}
```

> **Catatan:** Di Windows, gunakan garis miring maju atau backslash ganda di JSON (contoh: `"C:/Users/kamu/vaultra/vaultra.json"`). Jika Claude Desktop tidak mewarisi User `PATH`, tulis path lengkap binary (`%LOCALAPPDATA%\Vaultra\bin\vaultra.exe` atau `~/.local/bin/vaultra`).

Tutup total lalu buka ulang Claude Desktop (keluar dari system tray / menu bar) setelah menyimpan perubahan.

## Cursor & Windsurf (stdio atau Remote HTTP) {#cursor-and-windsurf}

Sunting `.cursor/mcp.json` (khusus proyek) atau `~/.cursor/mcp.json` (global), atau `~/.codeium/windsurf/mcp_config.json` untuk Windsurf.

**Opsi A — `--stdio` Lokal:**

```json
{
  "mcpServers": {
    "vaultra": {
      "command": "vaultra",
      "args": ["--stdio", "--config", "/path/absolut/ke/vaultra.json"]
    }
  }
}
```

**Opsi B — Streamable HTTP Remote dengan Static PAT:**

Buat PAT terlebih dahulu di **Dasbor → Auth & Connectors → Personal Access Tokens**, lalu pasang:

```json
{
  "mcpServers": {
    "vaultra": {
      "url": "https://memory.domainkamu.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<PAT_KAMU>"
      }
    }
  }
}
```

## Antigravity IDE (Remote HTTP PAT) {#antigravity-ide}

Pada konfigurasi MCP Antigravity (`mcp_config.json`), gunakan properti `serverUrl` beserta Static Bearer PAT:

```json
{
  "mcpServers": {
    "vaultra": {
      "serverUrl": "https://memory.domainkamu.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<PAT_KAMU>"
      }
    }
  }
}
```

Jika kamu sedang bermigrasi dari `central-memory-mcp` dan masih memakai token lama `cmm_live_*` di beberapa perangkat, tambahkan `cmm_live_` pada `Vaultra__Auth__AcceptedPatPrefixes` supaya Antigravity tetap terhubung selama masa rotasi token.

## VS Code GitHub Copilot {#vscode-copilot}

Buat atau perbarui `.vscode/mcp.json` di workspace kamu (atau pengaturan user) memakai skema `servers` VS Code:

**`--stdio` Lokal:**

```json
{
  "servers": {
    "vaultra": {
      "type": "stdio",
      "command": "vaultra",
      "args": ["--stdio", "--config", "/path/absolut/ke/vaultra.json"]
    }
  }
}
```

**Streamable HTTP Remote (dengan prompt rahasia interaktif agar PAT tidak masuk Git):**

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
      "url": "https://memory.domainkamu.com/mcp",
      "headers": {
        "Authorization": "Bearer ${input:vaultra_pat}"
      }
    }
  }
}
```

## OpenAI Codex CLI {#openai-codex}

Tambahkan konfigurasi Vaultra ke `~/.codex/config.toml`:

**`--stdio` Lokal:**

```toml
[mcp_servers.vaultra]
command = "vaultra"
args = ["--stdio", "--config", "/path/absolut/ke/vaultra.json"]
```

**Streamable HTTP Remote (memakai variabel lingkungan untuk token Bearer):**

```toml
[mcp_servers.vaultra]
url = "https://memory.domainkamu.com/mcp"
bearer_token_env_var = "VAULTRA_PAT"
```

Ekspor `VAULTRA_PAT="vlt_live_<PAT_KAMU>"` di terminal sebelum menjalankan `codex`.

## Gemini Web Custom MCP Connector (OAuth 2.1 + PKCE S256) {#gemini-web-oauth}

Vaultra MCP mengimplementasikan discovery Dual RFC 9728 + RFC 8414 serta OAuth 2.1 Authorization Code + PKCE (`S256`) secara native untuk **Gemini Web**:

1. Pastikan Vaultra dapat diakses melalui HTTPS (lewat Cloudflare Tunnel, Caddy, atau Nginx) dengan `Vaultra__PublicBaseUrl=https://memory.domainkamu.com` dan `Vaultra__TrustProxyHeaders=true`.
2. Buka `https://memory.domainkamu.com/dashboard` lalu masuk dengan Owner Passphrase.
3. Buka tab **Auth & Connectors** dan salin:
   - **MCP Server URL:** `https://memory.domainkamu.com/mcp`
   - **Client ID:** `vlt_client_...`
   - Klik **Rotate Secret** (`grace_10m`) dan salin **Client Secret** sekali tampil (`vlt_sec_...`).
4. Di **Gemini Web → Settings → Connectors → Add Custom MCP Connector**, masukkan MCP Server URL, Client ID, dan Client Secret, lalu klik **Connect**.
5. Gemini akan mengarahkan browser ke `https://memory.domainkamu.com/oauth/authorize`.
   - Karena cookie admin menerapkan `SameSite=Strict`, navigasi lintas-situs dari Google tidak mengirim cookie Dasbor secara otomatis. Kamu bisa langsung memasukkan Owner Passphrase di halaman consent **atau** membuka Dasbor di tab lain dan menekan tombol **Approve** pada banner SSE live.
6. Setelah disetujui, Gemini menukar authorization code + PKCE verifier di `/oauth/token` dan mengelola refresh token bergilir (`vlt_rt_*`) secara otomatis.

> **Keamanan:** Secara bawaan, `Vaultra.Auth.AllowedRedirectUriPatterns` mengizinkan `https://*.google.com/*` serta callback loopback (`http://127.0.0.1:*/*`, `http://localhost:*/*`, `http://[::1]:*/*`). Jika kamu memakai klien OAuth web lain, tambahkan pola origin callback-nya secara eksplisit di `vaultra.json`.

## Pairing dengan Haspra MCP (Workspace Lokal + Memori) {#pairing-with-haspra}

Pasangkan **Vaultra MCP** dengan **[Haspra MCP](https://kevinap29.github.io/haspra/)** (bridge workspace `.NET 10` lokal dengan 5-Gate security & Built-In SDLC Pack) dalam satu file konfigurasi agar agent otomatis menjalankan `memory_search` di tahap discovery dan menyimpan keputusan arsitektur via `memory_store` setelah verifikasi:

```json
{
  "mcpServers": {
    "haspra": {
      "serverUrl": "http://127.0.0.1:5100/mcp",
      "headers": {
        "Authorization": "Bearer haspra_live_<PAT_HASPRA_KAMU>"
      }
    },
    "vaultra": {
      "serverUrl": "https://memory.domainkamu.com/mcp",
      "headers": {
        "Authorization": "Bearer vlt_live_<PAT_VAULTRA_KAMU>"
      }
    }
  }
}
```

Pertahankan nama key `"vaultra"` agar terdeteksi otomatis oleh Built-In SDLC Pack Haspra. `SecretGuard` Vaultra secara otomatis memblokir token `haspra_*` dan `mur_*`, sementara `OutputRedactor` Haspra meredaksi token `vlt_*` dari output file dan command.

## Pairing dengan Muara Gateway (Proxy MCP Terpadu) {#pairing-with-muara}

Vaultra langsung kompatibel sebagai upstream Streamable HTTP di balik **[Muara Gateway](https://github.com/kevinap29/muara)** (`Stateless = true`, autentikasi PAT Bearer, dan header `Origin` kosong diizinkan untuk komunikasi server-to-server). `SecretGuard` dan redaktor log Vaultra secara otomatis memblokir serta meredaksi token `mur_{live,at,rt,sec,code,sess,poll}_*` milik Muara.

* **Mode native (`systemd`) atau Docker `network_mode: host`:** Arahkan URL upstream Muara ke `http://127.0.0.1:8101/mcp` (atau domain HTTPS publik Anda). Bawaan `AllowedHosts` Vaultra (`localhost;127.0.0.1`) langsung berjalan tanpa konfigurasi host tambahan.
* **Mode bridge Docker Compose:** Jika Muara memanggil Vaultra melalui `http://host.docker.internal:8101/mcp`, tambahkan `host.docker.internal` ke `AllowedHosts` Vaultra (misalnya `AllowedHosts=localhost;127.0.0.1;host.docker.internal`) agar Host Filtering ASP.NET Core menerima permintaan bridge tersebut.

## Verifikasi Koneksi Klien {#verify-connection}

Setelah klien AI tersambung, lakukan uji cepat *end-to-end* dengan meminta agent menjalankan:

1. *"Panggil `memory_status` dan laporkan provider storage serta embedding yang sedang aktif."*
2. *"Simpan catatan percobaan di kategori `note` untuk repo `demo` menggunakan `memory_store`."*
3. *"Cari kembali catatan percobaan tersebut menggunakan `memory_search`."*

Untuk instalasi HTTP remote, buka **Dasbor → Audit Log** dan pastikan setiap pemanggilan muncul dengan hasil `Success` serta label klien yang sesuai (nama PAT atau konektor OAuth).
