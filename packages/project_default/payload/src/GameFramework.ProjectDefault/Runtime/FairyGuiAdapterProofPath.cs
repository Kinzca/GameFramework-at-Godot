using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default proof boundary for a future FairyGUI UI adapter.
/// </summary>
public sealed class FairyGuiAdapterProofPath
{
    /// <summary>Default local Godot plugin descriptor expected for the FairyGUI adapter proof.</summary>
    public const string DefaultPluginDescriptorPath = "addons/fairygui/plugin.cfg";

    /// <summary>Stable FairyGUI loading UI key migrated from the Unity reference template.</summary>
    public const string LoadingUiKey = "ui.fairygui.loading";

    /// <summary>Stable FairyGUI start/home UI key migrated from the Unity reference template.</summary>
    public const string StartUiKey = "ui.fairygui.start";

    /// <summary>Stable FairyGUI game/guide UI key migrated from the Unity reference template.</summary>
    public const string GameUiKey = "ui.fairygui.game";

    private static readonly string[] RequiredKeys = [LoadingUiKey, StartUiKey, GameUiKey];
    private readonly IReadOnlyDictionary<string, ResourceCatalogEntry> _entriesByKey;
    private readonly bool _pluginDescriptorPresent;
    private readonly string _pluginDescriptorPath;

    /// <summary>Creates a FairyGUI adapter proof path from already-discovered plugin and catalog state.</summary>
    public FairyGuiAdapterProofPath(
        IEnumerable<ResourceCatalogEntry> packageEntries,
        bool pluginDescriptorPresent,
        string pluginDescriptorPath = DefaultPluginDescriptorPath)
    {
        ArgumentNullException.ThrowIfNull(packageEntries);
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginDescriptorPath);

        _entriesByKey = packageEntries
            .Where(entry => entry is not null)
            .GroupBy(entry => entry.ResourceKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        _pluginDescriptorPresent = pluginDescriptorPresent;
        _pluginDescriptorPath = pluginDescriptorPath.Trim().Replace('\\', '/');
    }

    /// <summary>Gets the ordered stable UI keys covered by the proof path.</summary>
    public static IReadOnlyList<string> DefaultUiKeys => Array.AsReadOnly(RequiredKeys);

    /// <summary>Builds an open/close plan without invoking FairyGUI or Godot APIs.</summary>
    public static IReadOnlyList<FairyGuiAdapterProofOperation> CreateDefaultOperations()
    {
        return Array.AsReadOnly(
        [
            FairyGuiAdapterProofOperation.Open(LoadingUiKey, UiLayer.Loading),
            FairyGuiAdapterProofOperation.Close(LoadingUiKey, UiLayer.Loading),
            FairyGuiAdapterProofOperation.Open(StartUiKey, UiLayer.Screen),
            FairyGuiAdapterProofOperation.Close(StartUiKey, UiLayer.Screen),
            FairyGuiAdapterProofOperation.Open(GameUiKey, UiLayer.Screen),
            FairyGuiAdapterProofOperation.Close(GameUiKey, UiLayer.Screen)
        ]);
    }

    /// <summary>
    /// Evaluates whether the FairyGUI proof path can run, or returns exact non-Core-blocking blockers.
    /// </summary>
    public FairyGuiAdapterProofResult Evaluate()
    {
        var issues = new List<FairyGuiAdapterProofIssue>();
        var operations = CreateDefaultOperations();

        if (!_pluginDescriptorPresent)
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.plugin_missing",
                $"FairyGUI plugin descriptor is missing at `{_pluginDescriptorPath}`.",
                "Install or enable the Godot FairyGUI plugin before running the adapter proof walkthrough.",
                blocksCoreBoot: false));
        }

        foreach (var key in RequiredKeys)
        {
            ValidateKeyAndCatalogEntry(key, issues);
        }

        if (issues.Count > 0)
        {
            return FairyGuiAdapterProofResult.Blocked(operations, issues);
        }

        return FairyGuiAdapterProofResult.Ready(operations);
    }

    private void ValidateKeyAndCatalogEntry(string key, List<FairyGuiAdapterProofIssue> issues)
    {
        if (!UiKey.TryNormalize(key, out _) || !ResourceKey.TryNormalize(key, out _))
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.key_invalid",
                $"FairyGUI UI/resource key `{key}` is not a stable framework key.",
                "Use lowercase dotted UI keys shared by IUiService and GF-RESOURCE.",
                blocksCoreBoot: false));
            return;
        }

        if (!_entriesByKey.TryGetValue(key, out var entry))
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.package_missing",
                $"FairyGUI package catalog entry is missing for `{key}`.",
                "Declare the migrated FairyGUI package bytes in the Project Default FairyGUI catalog.",
                blocksCoreBoot: false));
            return;
        }

        if (entry.Category != ResourceCatalogCategory.Ui)
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.category_mismatch",
                $"FairyGUI package `{key}` is cataloged as `{entry.Category}` instead of `Ui`.",
                "Catalog FairyGUI package bytes as UI resources owned by the adapter boundary.",
                blocksCoreBoot: false));
        }

        if (!string.Equals(entry.ExpectedType, ResourceCatalogEntry.BytesExpectedType, StringComparison.Ordinal))
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.expected_type_mismatch",
                $"FairyGUI package `{key}` expects `{entry.ExpectedType}` instead of `Bytes`.",
                "Use package bytes as the proof input until a concrete FairyGUI runtime adapter consumes them.",
                blocksCoreBoot: false));
        }

        if (!entry.Path.EndsWith("_fui.bytes", StringComparison.Ordinal))
        {
            issues.Add(new FairyGuiAdapterProofIssue(
                "gf.ui.fairygui.package_path_invalid",
                $"FairyGUI package `{key}` does not point at a `_fui.bytes` package payload.",
                "Point the FairyGUI proof catalog at migrated FrameworkLoading/Home/Guide package bytes.",
                blocksCoreBoot: false));
        }
    }
}

/// <summary>
/// Stable status values for the FairyGUI adapter proof boundary.
/// </summary>
public enum FairyGuiAdapterProofStatus
{
    /// <summary>The proof path has all prerequisites needed to run a later adapter walkthrough.</summary>
    Ready,

    /// <summary>The proof path is blocked by missing adapter prerequisites without blocking Core boot.</summary>
    Blocked
}

/// <summary>
/// Describes one framework-level UI operation in the FairyGUI adapter proof plan.
/// </summary>
public sealed record FairyGuiAdapterProofOperation
{
    /// <summary>Creates a proof operation.</summary>
    public FairyGuiAdapterProofOperation(
        FairyGuiAdapterProofOperationKind kind,
        string uiKey,
        UiLayer layer)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported FairyGUI proof operation kind.");
        }

        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unsupported UI layer.");
        }

        Kind = kind;
        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        Layer = layer;
    }

    /// <summary>Gets the proof operation kind.</summary>
    public FairyGuiAdapterProofOperationKind Kind { get; }

    /// <summary>Gets the stable UI key passed through IUiService.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI layer used by the proof operation.</summary>
    public UiLayer Layer { get; }

    /// <summary>Creates an open operation.</summary>
    public static FairyGuiAdapterProofOperation Open(string uiKey, UiLayer layer)
    {
        return new FairyGuiAdapterProofOperation(FairyGuiAdapterProofOperationKind.Open, uiKey, layer);
    }

    /// <summary>Creates a close-by-key operation.</summary>
    public static FairyGuiAdapterProofOperation Close(string uiKey, UiLayer layer)
    {
        return new FairyGuiAdapterProofOperation(FairyGuiAdapterProofOperationKind.CloseByKey, uiKey, layer);
    }
}

/// <summary>
/// Operation kinds used by the FairyGUI adapter proof plan.
/// </summary>
public enum FairyGuiAdapterProofOperationKind
{
    /// <summary>Open a UI surface through IUiService.</summary>
    Open,

    /// <summary>Close a UI surface through IUiService by stable key.</summary>
    CloseByKey
}

/// <summary>
/// Non-Core-blocking issue detected by the FairyGUI adapter proof boundary.
/// </summary>
public sealed record FairyGuiAdapterProofIssue
{
    /// <summary>Creates an adapter proof issue.</summary>
    public FairyGuiAdapterProofIssue(
        string code,
        string message,
        string action,
        bool blocksCoreBoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        Code = code.Trim();
        Message = message.Trim();
        Action = action.Trim();
        BlocksCoreBoot = blocksCoreBoot;
    }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the human-readable diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets the recommended next action.</summary>
    public string Action { get; }

    /// <summary>Gets whether this issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot { get; }
}

/// <summary>
/// Pure result returned by the FairyGUI adapter proof boundary.
/// </summary>
public sealed record FairyGuiAdapterProofResult
{
    /// <summary>Creates a proof result.</summary>
    public FairyGuiAdapterProofResult(
        FairyGuiAdapterProofStatus status,
        IReadOnlyList<FairyGuiAdapterProofOperation> operations,
        IReadOnlyList<FairyGuiAdapterProofIssue> issues)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported FairyGUI proof status.");
        }

        ArgumentNullException.ThrowIfNull(operations);
        ArgumentNullException.ThrowIfNull(issues);

        Status = status;
        Operations = Array.AsReadOnly(operations.ToArray());
        Issues = Array.AsReadOnly(issues.ToArray());
    }

    /// <summary>Gets the proof status.</summary>
    public FairyGuiAdapterProofStatus Status { get; }

    /// <summary>Gets the stable UI operations that a concrete adapter walkthrough must execute.</summary>
    public IReadOnlyList<FairyGuiAdapterProofOperation> Operations { get; }

    /// <summary>Gets exact adapter proof blockers or validation issues.</summary>
    public IReadOnlyList<FairyGuiAdapterProofIssue> Issues { get; }

    /// <summary>Gets whether the proof path is ready for a runtime walkthrough.</summary>
    public bool Succeeded => Status == FairyGuiAdapterProofStatus.Ready;

    /// <summary>Gets whether any proof issue blocks Core boot.</summary>
    public bool BlocksCoreBoot => Issues.Any(issue => issue.BlocksCoreBoot);

    /// <summary>Creates a ready result.</summary>
    public static FairyGuiAdapterProofResult Ready(IReadOnlyList<FairyGuiAdapterProofOperation> operations)
    {
        return new FairyGuiAdapterProofResult(FairyGuiAdapterProofStatus.Ready, operations, Array.Empty<FairyGuiAdapterProofIssue>());
    }

    /// <summary>Creates a blocked result.</summary>
    public static FairyGuiAdapterProofResult Blocked(
        IReadOnlyList<FairyGuiAdapterProofOperation> operations,
        IReadOnlyList<FairyGuiAdapterProofIssue> issues)
    {
        return new FairyGuiAdapterProofResult(FairyGuiAdapterProofStatus.Blocked, operations, issues);
    }
}
