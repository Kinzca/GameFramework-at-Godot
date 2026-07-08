using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

public sealed class AiFrameworkConfig
{
    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; set; } = "1";

    [JsonPropertyName("id")]
    public string Id { get; set; } = "ccgs";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "CCGS Universal";

    [JsonPropertyName("repository_url")]
    public string RepositoryUrl { get; set; } = "https://github.com/Kinzca/CCGS_Universal_Version.git";

    [JsonPropertyName("reference")]
    public string Reference { get; set; } = "main";

    [JsonPropertyName("upstream_path")]
    public string UpstreamPath { get; set; } = ".ccgs-upstream";

    [JsonPropertyName("core_path")]
    public string CorePath { get; set; } = ".ccgs-core";

    [JsonPropertyName("data_path")]
    public string DataPath { get; set; } = "ccgs-data";

    [JsonPropertyName("generated_paths")]
    public List<string> GeneratedPaths { get; set; } =
    [
        ".ccgs-core/",
        ".ccgs-upstream/",
        "ccgs-data/",
        ".agents/",
        ".claude/",
        "AGENTS.md",
        "CLAUDE.md",
        "GEMINI.md",
        ".cursorrules"
    ];

    public static AiFrameworkConfig CreateDefault() => new();
}

public sealed class AiFrameworkStatus
{
    public bool UpstreamExists { get; init; }
    public bool CoreExists { get; init; }
    public bool InitScriptExists { get; init; }
    public bool DataExists { get; init; }
    public bool CodexEntryExists { get; init; }
    public bool AgentsBridgeExists { get; init; }
    public bool IgnoreRulesComplete { get; init; }
    public List<string> MissingIgnorePatterns { get; init; } = [];
}

public sealed record AiFrameworkOperationResult(
    string Id,
    bool Success,
    string Message,
    string Output);
