using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local stack for FairyGUI UIForms.
/// </summary>
public sealed class FairyGuiUiFormStack
{
    private const string EvidencePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";

    private readonly object _sync = new();
    private readonly FairyGuiUiFormLayerPolicy _layerPolicy;
    private readonly Func<Guid> _instanceIdFactory;
    private readonly List<FairyGuiUiFormStackEntry> _entries = [];
    private long _nextOpenSequence;

    /// <summary>Creates a UIForm stack using the default layer policy.</summary>
    public FairyGuiUiFormStack(
        FairyGuiUiFormLayerPolicy? layerPolicy = null,
        Func<Guid>? instanceIdFactory = null)
    {
        _layerPolicy = layerPolicy ?? FairyGuiUiFormLayerPolicy.Default;
        _instanceIdFactory = instanceIdFactory ?? Guid.NewGuid;
    }

    /// <summary>Gets the layer policy used by this stack.</summary>
    public FairyGuiUiFormLayerPolicy LayerPolicy => _layerPolicy;

    /// <summary>Gets the current stack entries in deterministic bottom-to-top order.</summary>
    public IReadOnlyList<FairyGuiUiFormStackEntry> Entries
    {
        get
        {
            lock (_sync)
            {
                return SnapshotEntries();
            }
        }
    }

    /// <summary>Gets the current top-most entry, if any.</summary>
    public FairyGuiUiFormStackEntry? Top
    {
        get
        {
            lock (_sync)
            {
                return OrderedEntries().LastOrDefault();
            }
        }
    }

    /// <summary>Returns whether an entry with the given key is active.</summary>
    public bool IsOpen(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out var normalizedKey) &&
            Entries.Any(entry => string.Equals(entry.UiKey, normalizedKey, StringComparison.Ordinal));
    }

    /// <summary>Attempts to resolve an active entry by handle.</summary>
    public bool TryGet(UiHandle handle, out FairyGuiUiFormStackEntry? entry)
    {
        ArgumentNullException.ThrowIfNull(handle);

        lock (_sync)
        {
            var index = FindIndexByHandle(handle);
            if (index < 0)
            {
                entry = null;
                return false;
            }

            entry = _entries[index];
            return true;
        }
    }

    /// <summary>Opens or pushes a UIForm onto the stack.</summary>
    public FairyGuiUiFormStackOperationResult Open(FairyGuiUiFormStackOpenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_sync)
        {
            if (!TryValidateOpenRequest(request, FairyGuiUiFormStackOperation.Open, out var normalizedKey, out var rule, out var failure))
            {
                return failure!;
            }

            var duplicateFailure = ValidateDuplicateAndLayerConflicts(
                FairyGuiUiFormStackOperation.Open,
                request,
                normalizedKey!,
                rule!,
                plannedRemovals: []);
            if (duplicateFailure is not null)
            {
                return duplicateFailure;
            }

            if (!TryCreateEntry(
                FairyGuiUiFormStackOperation.Open,
                request,
                normalizedKey!,
                rule!,
                out var entry,
                out var createFailure))
            {
                return createFailure!;
            }

            _entries.Add(entry!);
            return Success(
                FairyGuiUiFormStackOperation.Open,
                "FairyGUI UIForm stack opened an entry.",
                [entry.Handle]);
        }
    }

    /// <summary>Replaces the active entry for a replaceable role.</summary>
    public FairyGuiUiFormStackOperationResult Replace(FairyGuiUiFormStackOpenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_sync)
        {
            if (!TryValidateOpenRequest(request, FairyGuiUiFormStackOperation.Replace, out var normalizedKey, out var rule, out var failure))
            {
                return failure!;
            }

            if (!rule!.SupportsReplace)
            {
                return Fail(
                    FairyGuiUiFormStackOperation.Replace,
                    "FairyGUI UIForm stack rejected replace on a non-replaceable layer role.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.conflicting_layer_operation",
                        "UIForm replace is not valid for this layer role.",
                        "Use open/push for transient roles or request a replaceable role such as Screen or Loading.",
                        new Dictionary<string, string>
                        {
                            ["operation"] = FairyGuiUiFormStackOperation.Replace.ToString(),
                            ["ui_key"] = normalizedKey!,
                            ["layer"] = request.Descriptor.Layer.ToString(),
                            ["layer_role"] = rule.Role.ToString()
                        },
                        FrameworkDiagnosticSeverity.Warning));
            }

            var plannedRemovals = PlannedReplaceRemovals(rule.Role).ToArray();
            var duplicateFailure = ValidateDuplicateAndLayerConflicts(
                FairyGuiUiFormStackOperation.Replace,
                request,
                normalizedKey!,
                rule,
                plannedRemovals);
            if (duplicateFailure is not null)
            {
                return duplicateFailure;
            }

            if (!TryCreateEntry(
                FairyGuiUiFormStackOperation.Replace,
                request,
                normalizedKey!,
                rule,
                out var entry,
                out var createFailure))
            {
                return createFailure!;
            }

            foreach (var removal in plannedRemovals)
            {
                _entries.Remove(removal);
            }

            _entries.Add(entry!);
            return Success(
                FairyGuiUiFormStackOperation.Replace,
                "FairyGUI UIForm stack replaced the active entry.",
                plannedRemovals.Select(removal => removal.Handle).Concat([entry.Handle]).ToArray());
        }
    }

    /// <summary>Closes the top-most UIForm entry.</summary>
    public FairyGuiUiFormStackOperationResult CloseTop(string ownerSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        lock (_sync)
        {
            var top = OrderedEntries().LastOrDefault();
            if (top is null)
            {
                return NoOp(
                    FairyGuiUiFormStackOperation.CloseTop,
                    "FairyGUI UIForm stack is already empty.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.empty",
                        "Close top requested on an empty UIForm stack.",
                        "No repair is needed; verify the caller does not close more UIForms than it opens.",
                        new Dictionary<string, string> { ["owner_system"] = ownerSystem },
                        FrameworkDiagnosticSeverity.Info));
            }

            _entries.Remove(top);
            return Success(
                FairyGuiUiFormStackOperation.CloseTop,
                "FairyGUI UIForm stack closed the top entry.",
                [top.Handle]);
        }
    }

    /// <summary>Closes a UIForm entry by handle.</summary>
    public FairyGuiUiFormStackOperationResult Close(UiHandle handle, string ownerSystem)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        lock (_sync)
        {
            var index = FindIndexByHandle(handle);
            if (index < 0)
            {
                return Fail(
                    FairyGuiUiFormStackOperation.CloseHandle,
                    "FairyGUI UIForm stack rejected an unknown handle.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.unknown_handle",
                        "UIForm handle is not active in the stack.",
                        "Use the UiHandle returned by the stack open/replace result and avoid closing already-closed handles.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = handle.UiKey,
                            ["handle"] = handle.InstanceId.ToString("D"),
                            ["layer"] = handle.Layer.ToString()
                        },
                        FrameworkDiagnosticSeverity.Warning));
            }

            var entry = _entries[index];
            _entries.RemoveAt(index);
            return Success(
                FairyGuiUiFormStackOperation.CloseHandle,
                "FairyGUI UIForm stack closed the requested handle.",
                [entry.Handle]);
        }
    }

    /// <summary>Closes transient entries until a screen is top-most.</summary>
    public FairyGuiUiFormStackOperationResult CloseToScreen(string? screenUiKey, string ownerSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(screenUiKey) && !UiKey.TryNormalize(screenUiKey, out _))
            {
                return Fail(
                    FairyGuiUiFormStackOperation.CloseToScreen,
                    "FairyGUI UIForm stack rejected an invalid target screen key.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.invalid_ui_key",
                        "Close-to-screen target key is invalid.",
                        "Use a normalized UI key returned by the UIForm registry.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = screenUiKey!
                        },
                        FrameworkDiagnosticSeverity.Warning));
            }

            var ordered = OrderedEntries();
            var screen = string.IsNullOrWhiteSpace(screenUiKey)
                ? ordered.LastOrDefault(entry => entry.LayerRole == FairyGuiUiFormLayerRole.Screen)
                : ordered.LastOrDefault(entry =>
                    entry.LayerRole == FairyGuiUiFormLayerRole.Screen &&
                    string.Equals(entry.UiKey, UiKey.Require(screenUiKey), StringComparison.Ordinal));
            if (screen is null)
            {
                return Fail(
                    FairyGuiUiFormStackOperation.CloseToScreen,
                    "FairyGUI UIForm stack could not find a target screen.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.screen_missing",
                        "Close-to-screen requested but no matching screen is active.",
                        "Open or replace a Screen UIForm before closing transient forms to a screen.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = string.IsNullOrWhiteSpace(screenUiKey) ? "[top-screen]" : screenUiKey!
                        },
                        FrameworkDiagnosticSeverity.Warning));
            }

            var targetOrder = _layerPolicy.OrderOf(screen.LayerRole);
            var removals = ordered
                .Where(entry => ShouldCloseForScreenBoundary(entry, screen, targetOrder))
                .ToArray();
            if (removals.Length == 0)
            {
                return NoOp(
                    FairyGuiUiFormStackOperation.CloseToScreen,
                    "FairyGUI UIForm stack is already at the requested screen.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.already_at_screen",
                        "Close-to-screen found no transient UIForms above the target screen.",
                        "No repair is needed; the stack is already at the requested screen boundary.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = screen.UiKey
                        },
                        FrameworkDiagnosticSeverity.Info));
            }

            foreach (var removal in removals)
            {
                _entries.Remove(removal);
            }

            return Success(
                FairyGuiUiFormStackOperation.CloseToScreen,
                "FairyGUI UIForm stack closed entries above the target screen.",
                removals.Select(removal => removal.Handle).ToArray());
        }
    }

    /// <summary>Clears all UIForm entries.</summary>
    public FairyGuiUiFormStackOperationResult Clear(string ownerSystem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        lock (_sync)
        {
            if (_entries.Count == 0)
            {
                return NoOp(
                    FairyGuiUiFormStackOperation.Clear,
                    "FairyGUI UIForm stack is already clear.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.empty",
                        "Clear requested on an empty UIForm stack.",
                        "No repair is needed; verify duplicate cleanup calls are intentional.",
                        new Dictionary<string, string> { ["owner_system"] = ownerSystem },
                        FrameworkDiagnosticSeverity.Info));
            }

            var handles = OrderedEntries().Select(entry => entry.Handle).ToArray();
            _entries.Clear();
            return Success(
                FairyGuiUiFormStackOperation.Clear,
                "FairyGUI UIForm stack cleared all entries.",
                handles);
        }
    }

    /// <summary>Transitions lifecycle state for an active entry.</summary>
    public FairyGuiUiFormStackOperationResult TransitionLifecycle(
        UiHandle handle,
        FairyGuiUiFormLifecycleState nextState,
        string ownerSystem)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        lock (_sync)
        {
            var index = FindIndexByHandle(handle);
            if (index < 0)
            {
                return Fail(
                    FairyGuiUiFormStackOperation.LifecycleTransition,
                    "FairyGUI UIForm stack rejected lifecycle transition for an unknown handle.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.unknown_handle",
                        "Lifecycle transition handle is not active in the stack.",
                        "Use an active UiHandle from the stack before requesting lifecycle transitions.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = handle.UiKey,
                            ["handle"] = handle.InstanceId.ToString("D")
                        },
                        FrameworkDiagnosticSeverity.Warning));
            }

            if (!Enum.IsDefined(nextState))
            {
                return Fail(
                    FairyGuiUiFormStackOperation.LifecycleTransition,
                    "FairyGUI UIForm stack rejected an undefined lifecycle state.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.invalid_lifecycle_transition",
                        "Requested UIForm lifecycle state is undefined.",
                        "Use a defined FairyGuiUiFormLifecycleState value.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = handle.UiKey,
                            ["actual_state"] = _entries[index].State.ToString(),
                            ["expected_state"] = nextState.ToString()
                        },
                        FrameworkDiagnosticSeverity.Error));
            }

            var entry = _entries[index];
            if (!CanTransition(entry.State, nextState))
            {
                return Fail(
                    FairyGuiUiFormStackOperation.LifecycleTransition,
                    "FairyGUI UIForm stack rejected an invalid lifecycle transition.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.invalid_lifecycle_transition",
                        "Requested UIForm lifecycle transition is not allowed.",
                        "Follow the UIForm lifecycle order: registered/loading/opening/opened/closing/closed/disposed.",
                        new Dictionary<string, string>
                        {
                            ["owner_system"] = ownerSystem,
                            ["ui_key"] = entry.UiKey,
                            ["handle"] = entry.Handle.InstanceId.ToString("D"),
                            ["actual_state"] = entry.State.ToString(),
                            ["expected_state"] = nextState.ToString()
                        },
                        FrameworkDiagnosticSeverity.Error));
            }

            if (nextState is FairyGuiUiFormLifecycleState.Closed or FairyGuiUiFormLifecycleState.Disposed)
            {
                _entries.RemoveAt(index);
            }
            else
            {
                _entries[index] = entry.WithState(nextState);
            }

            return Success(
                FairyGuiUiFormStackOperation.LifecycleTransition,
                "FairyGUI UIForm stack applied lifecycle transition.",
                [handle]);
        }
    }

    private bool TryValidateOpenRequest(
        FairyGuiUiFormStackOpenRequest request,
        FairyGuiUiFormStackOperation operation,
        out string? normalizedKey,
        out FairyGuiUiFormLayerPolicyRule? rule,
        out FairyGuiUiFormStackOperationResult? failure)
    {
        normalizedKey = null;
        rule = null;
        failure = null;

        if (!UiKey.TryNormalize(request.Descriptor.UiKey, out normalizedKey))
        {
            failure = Fail(
                operation,
                "FairyGUI UIForm stack rejected an invalid UI key.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.invalid_ui_key",
                    "UIForm descriptor key is invalid for stack ownership.",
                    "Use a normalized UI key returned by the Project Default UIForm registry.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = request.Descriptor.UiKey,
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope
                    },
                    FrameworkDiagnosticSeverity.Warning));
            return false;
        }

        if (!Enum.IsDefined(request.Descriptor.Layer))
        {
            failure = Fail(
                operation,
                "FairyGUI UIForm stack rejected an invalid UI layer.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.invalid_layer",
                    "UIForm descriptor has an undefined Core UiLayer.",
                    "Use a defined Core UiLayer before opening the UIForm stack entry.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = normalizedKey,
                        ["layer"] = request.Descriptor.Layer.ToString(),
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope
                    },
                    FrameworkDiagnosticSeverity.Warning));
            return false;
        }

        if (!_layerPolicy.TryResolveRule(request.Descriptor.Layer, request.RequestedRole, out rule))
        {
            failure = Fail(
                operation,
                "FairyGUI UIForm stack rejected an incompatible layer role.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.invalid_layer_role",
                    "UIForm layer role does not match the descriptor Core layer.",
                    "Use Modal/SystemOverlay only with Core Overlay layer, or omit the role to use the policy default.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = normalizedKey,
                        ["layer"] = request.Descriptor.Layer.ToString(),
                        ["layer_role"] = request.RequestedRole?.ToString() ?? "[default]",
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope
                    },
                    FrameworkDiagnosticSeverity.Warning));
            return false;
        }

        return true;
    }

    private FairyGuiUiFormStackOperationResult? ValidateDuplicateAndLayerConflicts(
        FairyGuiUiFormStackOperation operation,
        FairyGuiUiFormStackOpenRequest request,
        string normalizedKey,
        FairyGuiUiFormLayerPolicyRule rule,
        IReadOnlyList<FairyGuiUiFormStackEntry> plannedRemovals)
    {
        var survivors = _entries.Except(plannedRemovals).ToArray();
        var activeKey = survivors.FirstOrDefault(entry => string.Equals(entry.UiKey, normalizedKey, StringComparison.Ordinal));
        if (activeKey is not null && (!request.AllowDuplicate || !rule.AllowsDuplicateKeys))
        {
            return Fail(
                operation,
                "FairyGUI UIForm stack rejected a duplicate open.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.duplicate_open",
                    "UIForm key is already open and duplicate opening is not allowed by policy.",
                    "Close the existing handle, call replace for replaceable layers, or explicitly allow duplicates on a layer that supports them.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = normalizedKey,
                        ["existing_handle"] = activeKey.Handle.InstanceId.ToString("D"),
                        ["layer"] = request.Descriptor.Layer.ToString(),
                        ["layer_role"] = rule.Role.ToString(),
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope
                    },
                    FrameworkDiagnosticSeverity.Warning));
        }

        if (!rule.AllowsMultipleEntries &&
            survivors.Any(entry => entry.LayerRole == rule.Role))
        {
            return Fail(
                operation,
                "FairyGUI UIForm stack rejected a conflicting layer operation.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.conflicting_layer_operation",
                    "Layer policy allows only one active UIForm for this role.",
                    "Use replace for replaceable roles or close the active UIForm before opening another one.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = normalizedKey,
                        ["layer"] = request.Descriptor.Layer.ToString(),
                        ["layer_role"] = rule.Role.ToString(),
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope
                    },
                    FrameworkDiagnosticSeverity.Warning));
        }

        return null;
    }

    private bool TryCreateEntry(
        FairyGuiUiFormStackOperation operation,
        FairyGuiUiFormStackOpenRequest request,
        string normalizedKey,
        FairyGuiUiFormLayerPolicyRule rule,
        out FairyGuiUiFormStackEntry? entry,
        out FairyGuiUiFormStackOperationResult? failure)
    {
        entry = null;
        failure = null;

        try
        {
            if (request.OpenedHandle is not null &&
                (!string.Equals(request.OpenedHandle.UiKey, normalizedKey, StringComparison.Ordinal) ||
                    request.OpenedHandle.Layer != request.Descriptor.Layer))
            {
                failure = Fail(
                    operation,
                    "FairyGUI UIForm stack rejected an opened handle that does not match the descriptor.",
                    Diagnostic(
                        "gf.ui.fairygui.uiform.stack.opened_handle_mismatch",
                        "Opened UIForm handle does not match the requested descriptor.",
                        "Track only handles returned by IUiService.OpenAsync for the same UI key and layer.",
                        new Dictionary<string, string>
                        {
                            ["ui_key"] = normalizedKey,
                            ["handle_ui_key"] = request.OpenedHandle.UiKey,
                            ["layer"] = request.Descriptor.Layer.ToString(),
                            ["handle_layer"] = request.OpenedHandle.Layer.ToString(),
                            ["layer_role"] = rule.Role.ToString(),
                            ["owner_system"] = request.OwnerSystem,
                            ["owner_scope"] = request.OwnerScope
                        },
                        FrameworkDiagnosticSeverity.Warning));
                return false;
            }

            var handle = request.OpenedHandle ?? new UiHandle(_instanceIdFactory(), normalizedKey, request.Descriptor.Layer);
            entry = new FairyGuiUiFormStackEntry(
                handle,
                rule.Role,
                FairyGuiUiFormLifecycleState.Opened,
                request.OwnerSystem,
                request.OwnerScope,
                _nextOpenSequence++);
            return true;
        }
        catch (Exception ex)
        {
            failure = Fail(
                operation,
                "FairyGUI UIForm stack could not create a stable handle.",
                Diagnostic(
                    "gf.ui.fairygui.uiform.stack.instance_id_failed",
                    "UIForm stack failed to create a valid UiHandle.",
                    "Verify the instance id factory returns non-empty stable GUID values.",
                    new Dictionary<string, string>
                    {
                        ["ui_key"] = normalizedKey,
                        ["layer"] = request.Descriptor.Layer.ToString(),
                        ["layer_role"] = rule.Role.ToString(),
                        ["owner_system"] = request.OwnerSystem,
                        ["owner_scope"] = request.OwnerScope,
                        ["exception"] = ex.GetType().Name
                    },
                    FrameworkDiagnosticSeverity.Error));
            return false;
        }
    }

    private IEnumerable<FairyGuiUiFormStackEntry> PlannedReplaceRemovals(FairyGuiUiFormLayerRole role)
    {
        if (role == FairyGuiUiFormLayerRole.Screen)
        {
            return _entries.Where(entry => _layerPolicy.GetRule(entry.LayerRole).ClosesOnScreenReplace);
        }

        return _entries.Where(entry => entry.LayerRole == role);
    }

    private bool ShouldCloseForScreenBoundary(
        FairyGuiUiFormStackEntry entry,
        FairyGuiUiFormStackEntry screen,
        int targetOrder)
    {
        var rule = _layerPolicy.GetRule(entry.LayerRole);
        if (!rule.ClosesOnScreenReplace)
        {
            return false;
        }

        var entryOrder = _layerPolicy.OrderOf(entry.LayerRole);
        return entryOrder > targetOrder ||
            (entryOrder == targetOrder && entry.OpenSequence > screen.OpenSequence);
    }

    private int FindIndexByHandle(UiHandle handle)
    {
        return _entries.FindIndex(entry =>
            entry.Handle.InstanceId == handle.InstanceId &&
            string.Equals(entry.Handle.UiKey, handle.UiKey, StringComparison.Ordinal) &&
            entry.Handle.Layer == handle.Layer);
    }

    private IReadOnlyList<FairyGuiUiFormStackEntry> SnapshotEntries()
    {
        return Array.AsReadOnly(OrderedEntries().ToArray());
    }

    private List<FairyGuiUiFormStackEntry> OrderedEntries()
    {
        return _entries
            .OrderBy(entry => _layerPolicy.OrderOf(entry.LayerRole))
            .ThenBy(entry => entry.OpenSequence)
            .ToList();
    }

    private FairyGuiUiFormStackOperationResult Success(
        FairyGuiUiFormStackOperation operation,
        string message,
        IReadOnlyList<UiHandle> affectedHandles)
    {
        return new FairyGuiUiFormStackOperationResult(
            operation,
            FairyGuiUiFormStackOperationStatus.Succeeded,
            message,
            affectedHandles,
            SnapshotEntries());
    }

    private FairyGuiUiFormStackOperationResult NoOp(
        FairyGuiUiFormStackOperation operation,
        string message,
        FairyGuiUiFormStackDiagnostic diagnostic)
    {
        return new FairyGuiUiFormStackOperationResult(
            operation,
            FairyGuiUiFormStackOperationStatus.NoOp,
            message,
            affectedHandles: [],
            SnapshotEntries(),
            [diagnostic]);
    }

    private FairyGuiUiFormStackOperationResult Fail(
        FairyGuiUiFormStackOperation operation,
        string message,
        FairyGuiUiFormStackDiagnostic diagnostic)
    {
        return new FairyGuiUiFormStackOperationResult(
            operation,
            FairyGuiUiFormStackOperationStatus.Failed,
            message,
            affectedHandles: [],
            SnapshotEntries(),
            [diagnostic]);
    }

    private static FairyGuiUiFormStackDiagnostic Diagnostic(
        string code,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context,
        FrameworkDiagnosticSeverity severity)
    {
        return new FairyGuiUiFormStackDiagnostic(
            code,
            message,
            severity,
            new FrameworkDiagnosticAction(
                "Fix FairyGUI UIForm stack",
                action,
                command: null,
                documentPath: EvidencePath),
            context);
    }

    private static bool CanTransition(
        FairyGuiUiFormLifecycleState current,
        FairyGuiUiFormLifecycleState next)
    {
        if (current == next)
        {
            return true;
        }

        return current switch
        {
            FairyGuiUiFormLifecycleState.Registered => next is
                FairyGuiUiFormLifecycleState.LoadingPackage or
                FairyGuiUiFormLifecycleState.Opening or
                FairyGuiUiFormLifecycleState.Failed or
                FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.LoadingPackage => next is
                FairyGuiUiFormLifecycleState.Opening or
                FairyGuiUiFormLifecycleState.Failed or
                FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Opening => next is
                FairyGuiUiFormLifecycleState.Opened or
                FairyGuiUiFormLifecycleState.Failed or
                FairyGuiUiFormLifecycleState.Closing or
                FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Opened => next is
                FairyGuiUiFormLifecycleState.Closing or
                FairyGuiUiFormLifecycleState.Failed or
                FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Closing => next is
                FairyGuiUiFormLifecycleState.Closed or
                FairyGuiUiFormLifecycleState.Failed or
                FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Closed => next == FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Failed => next == FairyGuiUiFormLifecycleState.Disposed,
            FairyGuiUiFormLifecycleState.Disposed => false,
            _ => false
        };
    }
}
