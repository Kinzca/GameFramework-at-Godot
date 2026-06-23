using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

public sealed class LockFile
{
    [JsonPropertyName("lock_version")]
    public string LockVersion { get; set; } = "1";

    [JsonPropertyName("installed")]
    public List<LockEntry> Installed { get; set; } = [];
}

public sealed class LockEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("category")]
    public string Category { get; set; } = "";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "";

    [JsonPropertyName("source_url")]
    public string SourceUrl { get; set; } = "";

    [JsonPropertyName("target_path")]
    public string TargetPath { get; set; } = "";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }
}
