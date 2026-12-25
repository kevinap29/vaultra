export const SITE_NAME = 'Vaultra MCP';
export const APP_VERSION = 'v1.0.0';
export const TEST_COUNT_RATIO = '78/78';
export const DEFAULT_DOC_SLUG = 'quick-start';

export const SITE_ORIGIN = 'https://kevinap29.github.io';
export const SITE_BASE_URL = 'https://kevinap29.github.io/vaultra';
export const OG_IMAGE_URL = `${SITE_BASE_URL}/og-image.png`;
export const AUTHOR_URL = 'https://kevinap29.github.io';

export const STORAGE_KEYS = {
	theme: 'vaultra-theme',
	lang: 'vaultra-lang'
} as const;

export const EXTERNAL_LINKS = {
	github: 'https://github.com/kevinap29/vaultra',
	githubSponsors: 'https://github.com/sponsors/kevinap29',
	discussions: 'https://github.com/kevinap29/vaultra/discussions',
	kofi: 'https://ko-fi.com/kevinap29',
	trakteer: 'https://trakteer.id/kevinap29',
	mainapidev: 'https://mainapidev.web.id',
	portfolio: 'https://kevinap29.github.io'
} as const;

export type InstallTabId = 'win' | 'unix' | 'docker' | 'stdio';

export interface InstallSnippet {
	id: InstallTabId;
	label: string;
	badge: string;
	cmd: string;
}

export const INSTALL_SNIPPETS: readonly InstallSnippet[] = [
	{
		id: 'win',
		label: 'Windows',
		badge: 'SHA-256 verified',
		cmd: 'irm https://raw.githubusercontent.com/kevinap29/vaultra/main/scripts/install.ps1 | iex'
	},
	{
		id: 'unix',
		label: 'macOS / Linux',
		badge: 'SHA-256 verified',
		cmd: 'curl -fsSL https://raw.githubusercontent.com/kevinap29/vaultra/main/scripts/install.sh | bash'
	},
	{
		id: 'docker',
		label: 'Docker',
		badge: 'cap_drop: ALL',
		cmd: 'docker compose -f deploy/docker-compose.yml up -d && docker compose -f deploy/docker-compose.yml run --rm vaultra doctor'
	},
	{
		id: 'stdio',
		label: 'Local --stdio',
		badge: 'Logs -> stderr',
		cmd: 'vaultra --stdio --config ./vaultra.json'
	}
] as const;

export interface QuickStartStep {
	step: string;
	cmd: string;
	titleEn: string;
	titleId: string;
	descEn: string;
	descId: string;
}

export const QUICK_START_STEPS: readonly QuickStartStep[] = [
	{
		step: '01',
		cmd: 'vaultra init && vaultra hash-passphrase',
		titleEn: 'Initialize Vault & Passphrase',
		titleId: 'Inisialisasi Vault & Passphrase',
		descEn:
			'Creates vaultra.json, SQLite WAL schema, and masked dashboard passphrase hash.',
		descId:
			'Membuat vaultra.json, skema SQLite WAL, dan hash passphrase dashboard bermasker.'
	},
	{
		step: '02',
		cmd: 'vaultra doctor && vaultra update --check',
		titleEn: 'Verify Health & Self-Update',
		titleId: 'Cek Kesehatan & Self-Update',
		descEn:
			'Validates storage, embeddings, security guards, and checks SHA-256 releases.',
		descId:
			'Memvalidasi storage, embedding, guard keamanan, dan cek rilis SHA-256.'
	},
	{
		step: '03',
		cmd: 'vaultra --stdio',
		titleEn: 'Start HTTP or Local --stdio',
		titleId: 'Jalankan HTTP atau --stdio Lokal',
		descEn:
			'Run `vaultra` for 127.0.0.1:8100 Streamable HTTP or `vaultra --stdio` for desktop IDEs.',
		descId:
			'Jalankan `vaultra` untuk Streamable HTTP 127.0.0.1:8100 atau `vaultra --stdio` di IDE.'
	}
] as const;

export type McpToolName = 'memory_search' | 'memory_store' | 'memory_forget' | 'memory_status';

export interface McpToolSpec {
	name: McpToolName;
	badge: string;
	req: string;
	res: string;
}

export const MCP_TOOLS: readonly McpToolSpec[] = [
	{
		name: 'memory_search',
		badge: 'Read · RRF Hybrid',
		req: '{\n  "query": "oauth pkce canonical redirect uri",\n  "namespace": "vaultra",\n  "limit": 5,\n  "min_score": 0.35\n}',
		res: '{\n  "total": 2,\n  "provider": "sqlite",\n  "results": [\n    {\n      "id": "mem_8f2a9c",\n      "kind": "decision",\n      "score": 0.941,\n      "summary": "Narrowed Option A AllowedRedirectUriPatterns"\n    }\n  ]\n}'
	},
	{
		name: 'memory_store',
		badge: 'Write · SecretGuard',
		req: '{\n  "content": "ONNX bge-small-en-v1.5 uses CLS index 0 + L2 norm.",\n  "topic_key": "embeddings/onnx-cls",\n  "kind": "architecture",\n  "tags": ["onnx", "embeddings"],\n  "namespace": "vaultra"\n}',
		res: '{\n  "stored": true,\n  "id": "mem_41b9d2",\n  "secret_guard": "passed",\n  "embedding_dim": 384,\n  "dedup_action": "upserted"\n}'
	},
	{
		name: 'memory_forget',
		badge: '4-Layer Guard',
		req: '{\n  "id": "mem_41b9d2",\n  "reason": "Superseded by v1.0.0 spec",\n  "confirm": true\n}',
		res: '{\n  "deleted": true,\n  "id": "mem_41b9d2",\n  "audit_logged": true\n}'
	},
	{
		name: 'memory_status',
		badge: 'Health & Capabilities',
		req: '{}',
		res: '{\n  "version": "1.0.0",\n  "store": "sqlite",\n  "embedding": "onnx (bge-small-en-v1.5)",\n  "mirror": "obsidian (mode-b)",\n  "memories_count": 1284,\n  "tests_passing": "78/78"\n}'
	}
] as const;

export interface SecurityCard {
	titleEn: string;
	titleId: string;
	badge: string;
	descEn: string;
	descId: string;
}

export const SECURITY_CARDS: readonly SecurityCard[] = [
	{
		titleEn: 'OAuth 2.1 + PKCE S256',
		titleId: 'OAuth 2.1 + PKCE S256',
		badge: 'RFC 9728 / 8414',
		descEn:
			'Authorization Code + PKCE S256, rotating refresh token families (BEGIN IMMEDIATE), client_secret_basic/post, and narrowed Option A redirect URI canonicalization.',
		descId:
			'Authorization Code + PKCE S256, rotasi refresh token (BEGIN IMMEDIATE), dan kanonisasi redirect URI Option A yang ketat.'
	},
	{
		titleEn: 'SecretGuard (15 Rules)',
		titleId: 'SecretGuard (15 Aturan)',
		badge: 'Pre-Embed Scan',
		descEn:
			'Scans Content, TopicKey, Tags, Links, Namespace, RepoName, and Subdir before embedding or upsert. 1:1 parity across backend & dashboard.',
		descId:
			'Memindai Content, TopicKey, Tags, Links, Namespace, RepoName, dan Subdir sebelum embed/upsert dengan paritas 1:1 backend & dashboard.'
	},
	{
		titleEn: 'VaultPathGuard',
		titleId: 'VaultPathGuard',
		badge: 'Symlink & 2 MiB',
		descEn:
			'Blocks symlink/reparse-point escapes and enforces a 2 MiB file-size cap in Obsidian Mode A/B vaults.',
		descId:
			'Mencegah escape symlink/reparse-point dan membatasi ukuran berkas maksimal 2 MiB di vault Obsidian Mode A/B.'
	},
	{
		titleEn: '4-Layer memory_forget',
		titleId: 'memory_forget 4 Lapis',
		badge: 'Fail-Closed',
		descEn:
			'Requires allow_remote_delete = true, explicit confirm = true, valid memory ID, and sanitized audit logging before any deletion.',
		descId:
			'Mewajibkan allow_remote_delete = true, confirm = true eksplisit, ID valid, dan pencatatan audit tersanitasi.'
	},
	{
		titleEn: 'Loopback & Dynamic SHA-256 CSP',
		titleId: 'Loopback & CSP SHA-256 Dinamis',
		badge: 'SameSite=Strict',
		descEn:
			'DirectPeerLoopbackMiddleware, fail-closed IsSameOriginRequest, Referrer-Policy: same-origin, and zero raw ex.Message leaks.',
		descId:
			'DirectPeerLoopbackMiddleware, IsSameOriginRequest fail-closed, Referrer-Policy: same-origin, tanpa kebocoran ex.Message.'
	},
	{
		titleEn: 'Low-RAM <448 MB Footprint',
		titleId: 'Jejak Memori <448 MB',
		badge: 'INT8 ONNX',
		descEn:
			'ONNX bge-small-en-v1.5 INT8 with EnableCpuMemArena=false, SemaphoreSlim(1,1), and Linux libc malloc_trim(0) for lean VPS containers.',
		descId:
			'ONNX bge-small-en-v1.5 INT8 dengan EnableCpuMemArena=false, SemaphoreSlim(1,1), dan malloc_trim(0) untuk VPS hemat RAM.'
	}
] as const;

export interface CliSearchItem {
	cmd: string;
	slug: string;
	descEn: string;
	descId: string;
}

export const CLI_SEARCH_COMMANDS: readonly CliSearchItem[] = [
	{
		cmd: 'vaultra init',
		slug: 'quick-start',
		descEn: 'Initialize vaultra.json and SQLite WAL migrations',
		descId: 'Inisialisasi vaultra.json dan migrasi SQLite WAL'
	},
	{
		cmd: 'vaultra hash-passphrase',
		slug: 'quick-start',
		descEn: 'Generate masked admin dashboard passphrase hash',
		descId: 'Buat hash passphrase dasbor admin secara bermasker'
	},
	{
		cmd: 'vaultra doctor',
		slug: 'cli-troubleshooting',
		descEn: 'Run health checks for storage, embeddings, and security guards',
		descId: 'Jalankan diagnostik storage, embedding, dan guard keamanan'
	},
	{
		cmd: 'vaultra update',
		slug: 'installation-update',
		descEn: 'Self-update CLI binary with fail-closed SHA-256 verification',
		descId: 'Perbarui biner CLI mandiri dengan verifikasi SHA-256 fail-closed'
	},
	{
		cmd: 'vaultra update --check',
		slug: 'installation-update',
		descEn: 'Check latest GitHub release without modifying binaries',
		descId: 'Periksa rilis GitHub terbaru tanpa mengubah biner'
	},
	{
		cmd: 'vaultra download-model',
		slug: 'embedding-providers',
		descEn: 'Download pinned INT8 bge-small-en-v1.5 ONNX model',
		descId: 'Unduh model ONNX INT8 bge-small-en-v1.5 terverifikasi'
	},
	{
		cmd: 'vaultra mirror-sync',
		slug: 'storage-providers',
		descEn: 'Synchronize one-way Obsidian Mode B Markdown mirror',
		descId: 'Sinkronisasi mirror Markdown Obsidian Mode B satu arah'
	},
	{
		cmd: 'vaultra --stdio',
		slug: 'mcp-clients',
		descEn: 'Run local MCP stdio transport with logs routed to stderr',
		descId: 'Jalankan transport MCP stdio lokal dengan log ke stderr'
	}
] as const;
