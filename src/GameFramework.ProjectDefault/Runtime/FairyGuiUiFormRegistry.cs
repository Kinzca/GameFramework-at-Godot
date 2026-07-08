using System.Collections.ObjectModel;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local lifecycle state for FairyGUI UIForms.
/// </summary>
public enum FairyGuiUiFormLifecycleState
{
    /// <summary>The UIForm descriptor is registered but no package load has started.</summary>
    Registered,

    /// <summary>The adapter is loading the FairyGUI package for the UIForm.</summary>
    LoadingPackage,

    /// <summary>The adapter is creating or attaching the UIForm instance.</summary>
    Opening,

    /// <summary>The UIForm is open and has a framework handle.</summary>
    Opened,

    /// <summary>The UIForm is closing.</summary>
    Closing,

    /// <summary>The UIForm has been closed and may be reopened.</summary>
    Closed,

    /// <summary>The UIForm failed to open, bind, or close.</summary>
    Failed,

    /// <summary>The UIForm instance has been disposed and cannot be reused.</summary>
    Disposed
}

/// <summary>
/// Static Project Default candidate descriptor for one FairyGUI UIForm.
/// </summary>
public sealed record FairyGuiUiFormDescriptor
{
    /// <summary>Creates a FairyGUI UIForm descriptor.</summary>
    public FairyGuiUiFormDescriptor(
        string uiKey,
        UiLayer layer,
        string packageResourceKey,
        string packageName,
        string componentName,
        string? generatedBindingTypeName = null)
    {
        UiKey = NormalizeCandidate(uiKey);
        Layer = layer;
        PackageResourceKey = NormalizeCandidate(packageResourceKey);
        PackageName = NormalizeCandidate(packageName);
        ComponentName = NormalizeCandidate(componentName);
        GeneratedBindingTypeName = NormalizeOptional(generatedBindingTypeName);
    }

    /// <summary>Gets the candidate stable framework UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the candidate framework layer requested for this UIForm.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the candidate GF-RESOURCE key for the FairyGUI package bytes.</summary>
    public string PackageResourceKey { get; }

    /// <summary>Gets the FairyGUI package name used inside the adapter.</summary>
    public string PackageName { get; }

    /// <summary>Gets the FairyGUI component/form name used inside the adapter.</summary>
    public string ComponentName { get; }

    /// <summary>Gets the generated binding type name, when this form has one.</summary>
    public string? GeneratedBindingTypeName { get; }

    private static string NormalizeCandidate(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

/// <summary>
/// Plain diagnostic emitted while validating FairyGUI UIForm descriptors.
/// </summary>
public sealed record FairyGuiUiFormRegistryDiagnostic
{
    /// <summary>Creates a UIForm registry diagnostic.</summary>
    public FairyGuiUiFormRegistryDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        FrameworkDiagnosticAction suggestedAction,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(suggestedAction);

        Code = code.Trim();
        SystemId = "GF-UI";
        Message = message.Trim();
        Severity = severity;
        SuggestedAction = suggestedAction;
        Audience = FrameworkDiagnosticAudience.Developer;
        BlocksCoreBoot = false;
        Context = CopyContext(context);
        RelatedAdrIds = Array.AsReadOnly(["ADR-0009", "ADR-0016"]);
        RelatedTraceabilityIds = Array.AsReadOnly([
            "TR-game-concept-004",
            "TR-game-concept-005",
            "TR-systems-index-013",
            "TR-systems-index-017",
            "TR-systems-index-021"
        ]);
    }

    /// <summary>Gets the stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning system id.</summary>
    public string SystemId { get; }

    /// <summary>Gets the diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets the diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets the primary audience for this diagnostic.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Gets the suggested remediation action.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Gets whether this issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot { get; }

    /// <summary>Gets sanitized plain-string context values.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    /// <summary>Gets related ADR ids.</summary>
    public IReadOnlyList<string> RelatedAdrIds { get; }

    /// <summary>Gets related traceability ids.</summary>
    public IReadOnlyList<string> RelatedTraceabilityIds { get; }

    private static IReadOnlyDictionary<string, string> CopyContext(IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return ReadOnlyDictionary<string, string>.Empty;
        }

        return new ReadOnlyDictionary<string, string>(
            context.ToDictionary(
                pair => RequireContextKey(pair.Key),
                pair => SanitizeContextValue(pair.Value),
                StringComparer.Ordinal));
    }

    private static string RequireContextKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return key.Trim();
    }

    private static string SanitizeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return IsUnsafeContextValue(normalized)
            ? "[redacted]"
            : normalized;
    }

    private static bool IsUnsafeContextValue(string normalized)
    {
        return normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.Contains("\\", StringComparison.Ordinal) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.StartsWith("~/", StringComparison.Ordinal) ||
            IsWindowsAbsolutePath(normalized);
    }

    private static bool IsWindowsAbsolutePath(string normalized)
    {
        return normalized.Length >= 3 &&
            char.IsLetter(normalized[0]) &&
            normalized[1] == ':' &&
            normalized[2] is '/' or '\\';
    }
}

/// <summary>
/// Plain validation result for FairyGUI UIForm descriptor registration.
/// </summary>
public sealed record FairyGuiUiFormRegistrationResult
{
    /// <summary>Creates a UIForm registration result.</summary>
    public FairyGuiUiFormRegistrationResult(
        IReadOnlyList<FairyGuiUiFormDescriptor> descriptors,
        IReadOnlyList<FairyGuiUiFormRegistryDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        ArgumentNullException.ThrowIfNull(diagnostics);

        Descriptors = Array.AsReadOnly(descriptors.ToArray());
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets whether registration validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets whether any issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot => Diagnostics.Any(diagnostic => diagnostic.BlocksCoreBoot);

    /// <summary>Gets descriptors that passed validation and were not rejected as duplicate keys.</summary>
    public IReadOnlyList<FairyGuiUiFormDescriptor> Descriptors { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<FairyGuiUiFormRegistryDiagnostic> Diagnostics { get; }
}

/// <summary>
/// Adapter-local registry for FairyGUI UIForm descriptors.
/// </summary>
public sealed class FairyGuiUiFormRegistry
{
    private readonly IReadOnlyDictionary<string, FairyGuiUiFormDescriptor> _descriptorsByKey;

    private FairyGuiUiFormRegistry(IReadOnlyDictionary<string, FairyGuiUiFormDescriptor> descriptorsByKey)
    {
        _descriptorsByKey = descriptorsByKey;
    }

    /// <summary>Gets descriptors in deterministic UI-key order.</summary>
    public IReadOnlyList<FairyGuiUiFormDescriptor> Descriptors =>
        Array.AsReadOnly(_descriptorsByKey.Values.OrderBy(descriptor => descriptor.UiKey, StringComparer.Ordinal).ToArray());

    /// <summary>Gets the number of registered descriptors.</summary>
    public int Count => _descriptorsByKey.Count;

    /// <summary>Returns whether the registry contains a UI key.</summary>
    public bool Contains(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out var normalizedKey) && _descriptorsByKey.ContainsKey(normalizedKey);
    }

    /// <summary>Attempts to resolve a descriptor by UI key.</summary>
    public bool TryGet(string uiKey, out FairyGuiUiFormDescriptor? descriptor)
    {
        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            descriptor = null;
            return false;
        }

        return _descriptorsByKey.TryGetValue(normalizedKey, out descriptor);
    }

    /// <summary>Creates a registry when every supplied descriptor passes validation.</summary>
    public static FairyGuiUiFormRegistrationResult TryCreate(
        IEnumerable<FairyGuiUiFormDescriptor?> descriptors,
        out FairyGuiUiFormRegistry? registry)
    {
        ArgumentNullException.ThrowIfNull(descriptors);

        var descriptorList = descriptors.ToArray();
        var validDescriptors = new List<FairyGuiUiFormDescriptor>();
        var diagnostics = new List<FairyGuiUiFormRegistryDiagnostic>();
        var keyCounts = CountUiKeys(descriptorList);
        var reportedDuplicateKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var descriptor in descriptorList)
        {
            if (ValidateCandidateDescriptor(descriptor, keyCounts, reportedDuplicateKeys, diagnostics))
            {
                validDescriptors.Add(descriptor!);
            }
        }

        if (diagnostics.Count > 0)
        {
            registry = null;
            return new FairyGuiUiFormRegistrationResult(validDescriptors, diagnostics);
        }

        registry = new FairyGuiUiFormRegistry(
            validDescriptors.ToDictionary(descriptor => descriptor.UiKey, StringComparer.Ordinal));
        return new FairyGuiUiFormRegistrationResult(validDescriptors, diagnostics);
    }

    /// <summary>Creates a registry or throws if any descriptor fails validation.</summary>
    public static FairyGuiUiFormRegistry Create(IEnumerable<FairyGuiUiFormDescriptor?> descriptors)
    {
        var result = TryCreate(descriptors, out var registry);
        if (!result.Succeeded)
        {
            throw new ArgumentException(result.Diagnostics[0].Message, nameof(descriptors));
        }

        return registry!;
    }

    private static bool ValidateCandidateDescriptor(
        FairyGuiUiFormDescriptor? descriptor,
        IReadOnlyDictionary<string, int> keyCounts,
        HashSet<string> reportedDuplicateKeys,
        List<FairyGuiUiFormRegistryDiagnostic> diagnostics)
    {
        if (descriptor is null)
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.descriptor_null",
                "FairyGUI UIForm descriptor is null.",
                "Remove the null descriptor or replace it with a complete UIForm descriptor.",
                new Dictionary<string, string> { ["descriptor"] = "null" }));
            return false;
        }

        var diagnosticCountBeforeDescriptor = diagnostics.Count;
        ValidateDescriptor(descriptor, diagnostics);
        var hasDescriptorDiagnostics = diagnostics.Count > diagnosticCountBeforeDescriptor;
        var hasDuplicateKey = ReportDuplicateKeyIfNeeded(descriptor, keyCounts, reportedDuplicateKeys, diagnostics);
        return !hasDescriptorDiagnostics && !hasDuplicateKey;
    }

    private static bool ReportDuplicateKeyIfNeeded(
        FairyGuiUiFormDescriptor descriptor,
        IReadOnlyDictionary<string, int> keyCounts,
        HashSet<string> reportedDuplicateKeys,
        List<FairyGuiUiFormRegistryDiagnostic> diagnostics)
    {
        if (!UiKey.TryNormalize(descriptor.UiKey, out var normalizedKey) ||
            !keyCounts.TryGetValue(normalizedKey, out var keyCount) ||
            keyCount <= 1)
        {
            return false;
        }

        if (reportedDuplicateKeys.Add(normalizedKey))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.duplicate_key",
                $"FairyGUI UIForm key `{normalizedKey}` is registered more than once.",
                "Keep exactly one UIForm descriptor per stable UiKey.",
                new Dictionary<string, string> { ["ui_key"] = normalizedKey }));
        }

        return true;
    }

    private static void ValidateDescriptor(
        FairyGuiUiFormDescriptor descriptor,
        List<FairyGuiUiFormRegistryDiagnostic> diagnostics)
    {
        if (!Enum.IsDefined(descriptor.Layer))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.invalid_layer",
                $"FairyGUI UIForm `{descriptor.UiKey}` has an invalid UI layer.",
                "Use a supported framework UiLayer value in the Project Default UIForm descriptor.",
                new Dictionary<string, string>
                {
                    ["ui_key"] = descriptor.UiKey,
                    ["layer"] = descriptor.Layer.ToString()
                }));
        }

        if (!UiKey.TryNormalize(descriptor.UiKey, out _))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.invalid_ui_key",
                "FairyGUI UIForm descriptor has an invalid UI key.",
                "Use lowercase stable UI keys with letters, digits, '.', '_' or '-'.",
                new Dictionary<string, string> { ["ui_key"] = descriptor.UiKey }));
        }

        if (!ResourceKey.TryNormalize(descriptor.PackageResourceKey, out _))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.invalid_package_key",
                $"FairyGUI UIForm `{descriptor.UiKey}` has an invalid package resource key.",
                "Use a stable GF-RESOURCE key for the FairyGUI package bytes.",
                new Dictionary<string, string>
                {
                    ["ui_key"] = descriptor.UiKey,
                    ["package_resource_key"] = descriptor.PackageResourceKey
                }));
        }

        if (string.IsNullOrWhiteSpace(descriptor.PackageName))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.missing_package_name",
                $"FairyGUI UIForm `{descriptor.UiKey}` is missing a package name.",
                "Set the FairyGUI package name in the Project Default UIForm descriptor.",
                new Dictionary<string, string> { ["ui_key"] = descriptor.UiKey }));
        }

        if (string.IsNullOrWhiteSpace(descriptor.ComponentName))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.missing_component_name",
                $"FairyGUI UIForm `{descriptor.UiKey}` is missing a component/form name.",
                "Set the FairyGUI component name in the Project Default UIForm descriptor.",
                new Dictionary<string, string> { ["ui_key"] = descriptor.UiKey }));
        }

        if (descriptor.GeneratedBindingTypeName is not null &&
            !IsValidBindingTypeName(descriptor.GeneratedBindingTypeName))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.uiform.invalid_binding_type",
                $"FairyGUI UIForm `{descriptor.UiKey}` has an invalid generated binding type name.",
                "Use a C# type-like generated binding name such as `FrameworkLoadingBinding`.",
                new Dictionary<string, string>
                {
                    ["ui_key"] = descriptor.UiKey,
                    ["binding_type"] = descriptor.GeneratedBindingTypeName
                }));
        }
    }

    private static bool IsValidBindingTypeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var trimmed = value.Trim();
        if (!char.IsLetter(trimmed[0]) && trimmed[0] != '_')
        {
            return false;
        }

        return trimmed.All(character => char.IsLetterOrDigit(character) || character is '_' or '.');
    }

    private static IReadOnlyDictionary<string, int> CountUiKeys(IEnumerable<FairyGuiUiFormDescriptor?> descriptors)
    {
        return descriptors
            .Where(descriptor => descriptor is not null && UiKey.TryNormalize(descriptor.UiKey, out _))
            .Select(descriptor =>
            {
                UiKey.TryNormalize(descriptor!.UiKey, out var normalizedKey);
                return normalizedKey;
            })
            .GroupBy(key => key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
    }

    private static FairyGuiUiFormRegistryDiagnostic CreateDiagnostic(
        string code,
        string message,
        string action,
        IReadOnlyDictionary<string, string>? context = null)
    {
        return new FairyGuiUiFormRegistryDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Warning,
            new FrameworkDiagnosticAction(
                "Fix FairyGUI UIForm descriptor",
                action,
                command: null,
                documentPath: "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-001-uiform-lifecycle-contract-and-registry-boundary.md"),
            context);
    }
}
