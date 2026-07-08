namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain-value runtime probe snapshot for headless smoke evidence.
/// </summary>
public sealed record FrameworkRuntimeProbeSnapshot(
    bool RootInstantiated,
    string BootState,
    int ServiceDescriptorCount,
    int RequiredCoreServiceDescriptorCount,
    int ProjectDefaultServiceDescriptorCount,
    bool ProcedureServiceAvailable,
    string CurrentProcedureId,
    int ProjectDefaultProcedureCount,
    bool ConfigServiceAvailable,
    bool ConfigLoaded,
    bool ResourceServiceAvailable,
    bool UiServiceAvailable,
    string RecentDiagnosticCodes = "",
    string RecentDiagnosticStages = "",
    string RecentDiagnosticRoutes = "",
    string RecentDiagnosticVisualPaths = "")
{
    /// <summary>Serializes the snapshot to a deterministic key/value line for Godot headless logs.</summary>
    public string ToEvidenceLine()
    {
        return string.Join(
            ";",
            $"root_instantiated={Format(RootInstantiated)}",
            $"boot_state={BootState}",
            $"service_descriptor_count={ServiceDescriptorCount}",
            $"required_core_descriptor_count={RequiredCoreServiceDescriptorCount}",
            $"project_default_service_descriptor_count={ProjectDefaultServiceDescriptorCount}",
            $"procedure_service_available={Format(ProcedureServiceAvailable)}",
            $"current_procedure_id={CurrentProcedureId}",
            $"project_default_procedure_count={ProjectDefaultProcedureCount}",
            $"config_service_available={Format(ConfigServiceAvailable)}",
            $"config_loaded={Format(ConfigLoaded)}",
            $"resource_service_available={Format(ResourceServiceAvailable)}",
            $"ui_service_available={Format(UiServiceAvailable)}",
            $"recent_diagnostic_codes={FormatText(RecentDiagnosticCodes)}",
            $"recent_diagnostic_stages={FormatText(RecentDiagnosticStages)}",
            $"recent_diagnostic_routes={FormatText(RecentDiagnosticRoutes)}",
            $"recent_diagnostic_visual_paths={FormatText(RecentDiagnosticVisualPaths)}");
    }

    private static string Format(bool value)
    {
        return value ? "true" : "false";
    }

    private static string FormatText(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "none" : value.Trim();
    }
}
