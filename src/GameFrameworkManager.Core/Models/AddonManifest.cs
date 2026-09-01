using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

public sealed class AddonManifest
{
    [JsonPropertyName("manifest_version")]
    public string ManifestVersion { get; set; } = "2";

    [JsonPropertyName("godot_version")]
    public string GodotVersion { get; set; } = "4.7";

    [JsonPropertyName("addons")]
    public List<AddonEntry> Addons { get; set; } = [];
}
