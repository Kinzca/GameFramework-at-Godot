using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

public sealed class AddonEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("category")]
    public string Category { get; set; } = "";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "";

    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "godot_addon";

    [JsonPropertyName("source_kind")]
    public string SourceKind { get; set; } = "manual";

    [JsonPropertyName("source_url")]
    public string SourceUrl { get; set; } = "";

    [JsonPropertyName("documentation_url")]
    public string DocumentationUrl { get; set; } = "";

    [JsonPropertyName("target_path")]
    public string TargetPath { get; set; } = "";

    [JsonPropertyName("archive_subdir")]
    public string ArchiveSubdir { get; set; } = "";

    [JsonPropertyName("enable_plugin")]
    public bool EnablePlugin { get; set; }

    [JsonPropertyName("plugin_name")]
    public string PluginName { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("manual_requirements")]
    public List<string> ManualRequirements { get; set; } = [];

    [JsonIgnore]
    public bool IsInstallable => SourceKind.Equals("zip", StringComparison.OrdinalIgnoreCase) &&
                                 !string.IsNullOrWhiteSpace(SourceUrl);
}
