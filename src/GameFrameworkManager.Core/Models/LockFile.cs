using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

public sealed class LockFile
{
    [JsonPropertyName("lock_version")]
    public string LockVersion { get; set; } = "2";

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

    [JsonPropertyName("source_kind")]
    public string SourceKind { get; set; } = "";

    [JsonPropertyName("source_path")]
    public string SourcePath { get; set; } = "";

    [JsonPropertyName("target_path")]
    public string TargetPath { get; set; } = "";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    [JsonPropertyName("dependencies")]
    public List<string> Dependencies { get; set; } = [];

    [JsonPropertyName("owned_files")]
    public List<OwnedFileEntry> OwnedFiles { get; set; } = [];
}

public sealed class OwnedFileEntry
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = "";

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = "";
}
