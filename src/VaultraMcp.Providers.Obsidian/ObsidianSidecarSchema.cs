namespace VaultraMcp.Providers.Obsidian;

/// <summary>
/// Milestone 1 schema resource anchor for the Obsidian / Markdown vault sidecar index.
/// Full Primary Store (Mode A) and One-Way Mirror (Mode B) implementations arrive in Milestone 2.
/// </summary>
public static class ObsidianSidecarSchema
{
    public const string EmbeddedSqlResourceName = "VaultraMcp.Providers.Obsidian.Sql.003_init_obsidian_sidecar.sql";
    public const string MigrationFileName = "003_init_obsidian_sidecar.sql";
}
