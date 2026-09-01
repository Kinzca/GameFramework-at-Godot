using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiUiFormStackTests
{
    public static void StackRecordsOpenEntriesWithLayerOwnershipAndOrdering()
    {
        var stack = CreateStack();

        var loading = stack.Open(CreateRequest("ui.fairygui.loading", UiLayer.Loading, ownerScope: "boot"));
        var screen = stack.Open(CreateRequest("ui.fairygui.home", UiLayer.Screen, ownerScope: "main-menu"));
        var popup = stack.Open(CreateRequest("ui.fairygui.notice", UiLayer.Popup, ownerScope: "notice"));
        var modal = stack.Open(CreateRequest(
            "ui.fairygui.confirm",
            UiLayer.Overlay,
            ownerScope: "confirm",
            requestedRole: FairyGuiUiFormLayerRole.Modal));
        var overlay = stack.Open(CreateRequest("ui.fairygui.system", UiLayer.Overlay, ownerScope: "system"));

        TestAssert.True(loading.Succeeded, loading.Message);
        TestAssert.True(screen.Succeeded, screen.Message);
        TestAssert.True(popup.Succeeded, popup.Message);
        TestAssert.True(modal.Succeeded, modal.Message);
        TestAssert.True(overlay.Succeeded, overlay.Message);
        TestAssert.Equal(5, stack.Entries.Count);
        TestAssert.Equal("ui.fairygui.home", stack.Entries[0].UiKey);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Screen, stack.Entries[0].LayerRole);
        TestAssert.Equal("main-menu", stack.Entries[0].OwnerScope);
        TestAssert.Equal("ui.fairygui.notice", stack.Entries[1].UiKey);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Popup, stack.Entries[1].LayerRole);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Modal, stack.Entries[2].LayerRole);
        TestAssert.Equal(FairyGuiUiFormLayerRole.SystemOverlay, stack.Entries[3].LayerRole);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Loading, stack.Entries[4].LayerRole);
        TestAssert.Equal(FairyGuiUiFormLifecycleState.Opened, stack.Entries[4].State);
        TestAssert.Equal("test.ui", stack.Entries[4].OwnerSystem);
        TestAssert.Equal(loading.AffectedHandles[0], stack.Entries[4].Handle);
        TestAssert.Equal(stack.Entries[4], stack.Top);
        TestAssert.True(stack.IsOpen("ui.fairygui.home"), "Stack should resolve opened entries by UI key.");
        TestAssert.True(stack.TryGet(modal.AffectedHandles[0], out var modalEntry), "Stack should resolve entries by UiHandle.");
        TestAssert.Equal(FairyGuiUiFormLayerRole.Modal, modalEntry!.LayerRole);
    }

    public static void LayerPolicyCoversRequiredRolesAndRejectsInvalidOperations()
    {
        var policy = FairyGuiUiFormLayerPolicy.Default;
        var roleNames = policy.Rules.Select(rule => rule.Role).ToHashSet();
        TestAssert.True(roleNames.Contains(FairyGuiUiFormLayerRole.Loading), "Layer policy should cover Loading.");
        TestAssert.True(roleNames.Contains(FairyGuiUiFormLayerRole.Screen), "Layer policy should cover Screen.");
        TestAssert.True(roleNames.Contains(FairyGuiUiFormLayerRole.Popup), "Layer policy should cover Popup.");
        TestAssert.True(roleNames.Contains(FairyGuiUiFormLayerRole.Modal), "Layer policy should cover Modal.");
        TestAssert.True(roleNames.Contains(FairyGuiUiFormLayerRole.SystemOverlay), "Layer policy should cover System/Overlay.");
        TestAssert.True(
            policy.GetRule(FairyGuiUiFormLayerRole.Modal).FrameworkLayer == UiLayer.Overlay,
            "Modal role should stay adapter-local on top of Core Overlay.");
        TestAssert.True(
            policy.GetRule(FairyGuiUiFormLayerRole.SystemOverlay).Order > policy.GetRule(FairyGuiUiFormLayerRole.Modal).Order,
            "System overlay should sort deterministically above modal.");

        var stack = CreateStack();
        var firstScreen = stack.Open(CreateRequest("ui.fairygui.home", UiLayer.Screen));
        var conflictingScreen = stack.Open(CreateRequest("ui.fairygui.guide", UiLayer.Screen));
        var invalidLayer = stack.Open(CreateRequest("ui.fairygui.invalid_layer", (UiLayer)999));
        var mismatchedRole = stack.Open(CreateRequest(
            "ui.fairygui.bad_role",
            UiLayer.Screen,
            requestedRole: FairyGuiUiFormLayerRole.Modal));

        TestAssert.True(firstScreen.Succeeded, firstScreen.Message);
        AssertResultDiagnostic(conflictingScreen, "gf.ui.fairygui.uiform.stack.conflicting_layer_operation");
        AssertResultDiagnostic(invalidLayer, "gf.ui.fairygui.uiform.stack.invalid_layer");
        AssertResultDiagnostic(mismatchedRole, "gf.ui.fairygui.uiform.stack.invalid_layer_role");

        var popupStack = CreateStack();
        var popup = popupStack.Open(CreateRequest("ui.fairygui.popup", UiLayer.Popup));
        var duplicatePopupRejected = popupStack.Open(CreateRequest("ui.fairygui.popup", UiLayer.Popup));
        var duplicatePopupAllowed = popupStack.Open(CreateRequest("ui.fairygui.popup", UiLayer.Popup, allowDuplicate: true));

        TestAssert.True(popup.Succeeded, popup.Message);
        AssertResultDiagnostic(duplicatePopupRejected, "gf.ui.fairygui.uiform.stack.duplicate_open");
        TestAssert.True(duplicatePopupAllowed.Succeeded, duplicatePopupAllowed.Message);
        TestAssert.Equal(2, popupStack.Entries.Count);
        TestAssert.True(
            duplicatePopupAllowed.AffectedHandles[0].InstanceId != popup.AffectedHandles[0].InstanceId,
            "Allowed duplicate popup opens should produce distinct handles.");
    }

    public static void StackOperationsReplaceCloseToScreenCloseHandleCloseTopAndClearDeterministically()
    {
        var stack = CreateStack();
        var loading = stack.Open(CreateRequest("ui.fairygui.loading", UiLayer.Loading));
        var home = stack.Replace(CreateRequest("ui.fairygui.home", UiLayer.Screen));

        TestAssert.True(loading.Succeeded, loading.Message);
        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(home.AffectedHandles.Any(handle => handle.UiKey == "ui.fairygui.loading"), "Screen replace should close Loading.");
        TestAssert.True(stack.Entries.Count == 1, "Screen replace should leave only Home; count=" + stack.Entries.Count);
        TestAssert.Equal("ui.fairygui.home", stack.Entries[0].UiKey);

        var popup = stack.Open(CreateRequest("ui.fairygui.popup", UiLayer.Popup));
        var modal = stack.Open(CreateRequest(
            "ui.fairygui.modal",
            UiLayer.Overlay,
            requestedRole: FairyGuiUiFormLayerRole.Modal));

        TestAssert.True(popup.Succeeded, popup.Message);
        TestAssert.True(modal.Succeeded, modal.Message);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Modal, stack.Top!.LayerRole);

        var closeToScreen = stack.CloseToScreen("ui.fairygui.home", "test.ui");
        TestAssert.True(closeToScreen.Succeeded, closeToScreen.Message);
        TestAssert.Equal(2, closeToScreen.AffectedHandles.Count);
        TestAssert.True(stack.Entries.Count == 1, "CloseToScreen should leave only Home; count=" + stack.Entries.Count);
        TestAssert.Equal("ui.fairygui.home", stack.Top!.UiKey);

        var closeTop = stack.CloseTop("test.ui");
        TestAssert.True(closeTop.Succeeded, closeTop.Message);
        TestAssert.True(stack.Entries.Count == 0, "CloseTop should leave stack empty; count=" + stack.Entries.Count);
        var emptyCloseTop = stack.CloseTop("test.ui");
        TestAssert.Equal(FairyGuiUiFormStackOperationStatus.NoOp, emptyCloseTop.Status);
        AssertResultDiagnostic(emptyCloseTop, "gf.ui.fairygui.uiform.stack.empty");

        var guide = stack.Open(CreateRequest("ui.fairygui.guide", UiLayer.Screen));
        var guideHandle = guide.AffectedHandles[0];
        var closeHandle = stack.Close(guideHandle, "test.ui");
        var unknownClose = stack.Close(guideHandle, "test.ui");
        TestAssert.True(closeHandle.Succeeded, closeHandle.Message);
        AssertResultDiagnostic(unknownClose, "gf.ui.fairygui.uiform.stack.unknown_handle");

        stack.Open(CreateRequest("ui.fairygui.loading", UiLayer.Loading));
        stack.Open(CreateRequest("ui.fairygui.notice", UiLayer.Popup));
        var clear = stack.Clear("test.ui");
        var repeatedClear = stack.Clear("test.ui");
        TestAssert.True(clear.Succeeded, clear.Message);
        TestAssert.True(clear.AffectedHandles.Count == 2, "Clear should affect Loading and Popup handles; count=" + clear.AffectedHandles.Count);
        TestAssert.Equal(0, stack.Entries.Count);
        TestAssert.Equal(FairyGuiUiFormStackOperationStatus.NoOp, repeatedClear.Status);
    }

    public static void CloseToScreenPreservesPersistentHudAndSystemOverlayRoles()
    {
        var stack = CreateStack();
        var home = stack.Replace(CreateRequest("ui.fairygui.home", UiLayer.Screen));
        var hud = stack.Open(CreateRequest("ui.fairygui.hud", UiLayer.Hud, ownerScope: "hud"));
        var popup = stack.Open(CreateRequest("ui.fairygui.popup", UiLayer.Popup, ownerScope: "popup"));
        var modal = stack.Open(CreateRequest(
            "ui.fairygui.modal",
            UiLayer.Overlay,
            ownerScope: "modal",
            requestedRole: FairyGuiUiFormLayerRole.Modal));
        var overlay = stack.Open(CreateRequest("ui.fairygui.system", UiLayer.Overlay, ownerScope: "system"));

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(hud.Succeeded, hud.Message);
        TestAssert.True(popup.Succeeded, popup.Message);
        TestAssert.True(modal.Succeeded, modal.Message);
        TestAssert.True(overlay.Succeeded, overlay.Message);

        var closeToScreen = stack.CloseToScreen("ui.fairygui.home", "test.ui");

        TestAssert.True(closeToScreen.Succeeded, closeToScreen.Message);
        TestAssert.Equal(2, closeToScreen.AffectedHandles.Count);
        TestAssert.True(closeToScreen.AffectedHandles.Any(handle => handle.UiKey == "ui.fairygui.popup"), "Popup should close to screen.");
        TestAssert.True(closeToScreen.AffectedHandles.Any(handle => handle.UiKey == "ui.fairygui.modal"), "Modal should close to screen.");
        TestAssert.True(stack.IsOpen("ui.fairygui.home"), "Screen should remain open.");
        TestAssert.True(stack.IsOpen("ui.fairygui.hud"), "HUD should persist across CloseToScreen.");
        TestAssert.True(stack.IsOpen("ui.fairygui.system"), "System overlay should persist across CloseToScreen.");
        TestAssert.True(!stack.IsOpen("ui.fairygui.popup"), "Popup should be removed.");
        TestAssert.True(!stack.IsOpen("ui.fairygui.modal"), "Modal should be removed.");
        TestAssert.Equal(FairyGuiUiFormLayerRole.SystemOverlay, stack.Top!.LayerRole);
    }

    public static void StackDiagnosticsAreActionableSanitizedAndCoverLifecycleFailures()
    {
        var stack = CreateStack();
        var opened = stack.Open(CreateRequest("ui.fairygui.home", UiLayer.Screen));
        var invalidTransition = stack.TransitionLifecycle(
            opened.AffectedHandles[0],
            FairyGuiUiFormLifecycleState.Registered,
            "test.ui");
        var validTransition = stack.TransitionLifecycle(
            opened.AffectedHandles[0],
            FairyGuiUiFormLifecycleState.Closing,
            "test.ui");
        var closedTransition = stack.TransitionLifecycle(
            opened.AffectedHandles[0],
            FairyGuiUiFormLifecycleState.Closed,
            "test.ui");

        AssertResultDiagnostic(invalidTransition, "gf.ui.fairygui.uiform.stack.invalid_lifecycle_transition");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, invalidTransition.Diagnostics[0].Severity);
        TestAssert.Equal(FairyGuiUiFormLifecycleState.Opened.ToString(), invalidTransition.Diagnostics[0].Context["actual_state"]);
        TestAssert.Equal(FairyGuiUiFormLifecycleState.Registered.ToString(), invalidTransition.Diagnostics[0].Context["expected_state"]);
        TestAssert.True(validTransition.Succeeded, validTransition.Message);
        TestAssert.True(closedTransition.Succeeded, closedTransition.Message);
        TestAssert.Equal(0, stack.Entries.Count);

        var diagnostic = new FairyGuiUiFormStackDiagnostic(
            "gf.ui.fairygui.uiform.stack.test",
            "Test diagnostic.",
            FrameworkDiagnosticSeverity.Warning,
            new FrameworkDiagnosticAction(
                "Fix FairyGUI UIForm stack",
                "Use project-relative ids.",
                documentPath: "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md"),
            new Dictionary<string, string>
            {
                ["safe_ui_key"] = "ui.fairygui.home",
                ["unsafe_abs"] = "/Users/example/addons/fairygui/plugin.cfg",
                ["unsafe_uri"] = "res://addons/fairygui/plugin.cfg",
                ["unsafe_windows"] = "C:/Users/example/addons/fairygui/plugin.cfg"
            });

        AssertStackDiagnosticShape(diagnostic);
        TestAssert.Equal("ui.fairygui.home", diagnostic.Context["safe_ui_key"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_abs"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_uri"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_windows"]);
    }

    public static void StackPayloadsAndCoreBoundaryRemainFairyGuiRuntimeFree()
    {
        foreach (var type in PlainStackPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }

            TestAssert.Equal("GameFrameworkAtGodot.Runtime.FairyGui", type.Namespace);
        }

        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));
        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("UIForm", StringComparison.Ordinal), "Core runtime source must not reference UIForm adapter types.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not depend on Project Default.");

        foreach (var relative in StackSourceFiles())
        {
            var source = File.ReadAllText(Path.Combine(root, relative));
            foreach (var token in new[] { "using Godot", "global::FairyGUI", "FairyGUI.", "Godot.Node", "Godot.Control", "Godot.Resource", "PackedScene", "ResourceLoader", "SceneTree", "Variant" })
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{relative} should not expose concrete Godot/FairyGUI runtime tokens.");
            }
        }
    }

    public static void EvidenceDocumentsRuntimeStackCoverage()
    {
        var evidence = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "fairygui-uiform-runtime-stack.md"));

        TestAssert.True(evidence.Contains("Story 001", StringComparison.Ordinal), "Evidence should identify Story 001.");
        TestAssert.True(evidence.Contains("FAIRYGUI_UIFORM_RUNTIME_STACK_STORY_001_PASS", StringComparison.Ordinal), "Evidence should include the pass marker.");
        TestAssert.True(evidence.Contains("FairyGuiUiFormStackTests", StringComparison.Ordinal), "Evidence should link the stack tests.");
        TestAssert.True(evidence.Contains("Loading / Screen / Popup / Modal / SystemOverlay", StringComparison.Ordinal), "Evidence should document required layer roles.");
        TestAssert.True(evidence.Contains("gf.ui.fairygui.uiform.stack.duplicate_open", StringComparison.Ordinal), "Evidence should list duplicate diagnostics.");
        TestAssert.True(evidence.Contains("Core boundary", StringComparison.Ordinal), "Evidence should document Core boundary status.");
        TestAssert.True(evidence.Contains("CloseToScreen preserves Hud/SystemOverlay", StringComparison.Ordinal), "Evidence should document persistent layer behavior.");
        TestAssert.True(evidence.Contains("LIVE VISUAL ROUTING CLAIM", StringComparison.Ordinal), "Evidence should record the Story 005 visual routing proof.");
        TestAssert.True(evidence.Contains("GF_UIFORM_ROUTE", StringComparison.Ordinal), "Evidence should tie visual routing proof to route probes.");
    }

    private static FairyGuiUiFormStack CreateStack()
    {
        return new FairyGuiUiFormStack(instanceIdFactory: CreateSequentialGuidFactory());
    }

    private static FairyGuiUiFormStackOpenRequest CreateRequest(
        string uiKey,
        UiLayer layer,
        string ownerScope = "unit",
        bool allowDuplicate = false,
        FairyGuiUiFormLayerRole? requestedRole = null)
    {
        return new FairyGuiUiFormStackOpenRequest(
            new FairyGuiUiFormDescriptor(
                uiKey,
                layer,
                uiKey,
                PackageNameFor(uiKey),
                ComponentNameFor(uiKey),
                GeneratedBindingNameFor(uiKey)),
            "test.ui",
            ownerScope,
            allowDuplicate,
            requestedRole);
    }

    private static string PackageNameFor(string uiKey)
    {
        return uiKey
            .Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Last()
            .Replace("_", string.Empty, StringComparison.Ordinal);
    }

    private static string ComponentNameFor(string uiKey)
    {
        return uiKey.Replace('.', '_') + "_main";
    }

    private static string GeneratedBindingNameFor(string uiKey)
    {
        return string.Concat(
            uiKey
                .Split(new[] { '.', '_', '-' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("dddddddd-dddd-dddd-dddd-" + text);
        };
    }

    private static void AssertResultDiagnostic(FairyGuiUiFormStackOperationResult result, string expectedCode)
    {
        TestAssert.True(result.Diagnostics.Any(diagnostic => diagnostic.Code == expectedCode), "Expected stack diagnostic: " + expectedCode);
        var diagnostic = result.Diagnostics.First(diagnostic => diagnostic.Code == expectedCode);
        AssertStackDiagnosticShape(diagnostic);
        if (result.Status == FairyGuiUiFormStackOperationStatus.Failed)
        {
            TestAssert.True(result.Failed, "Failed operation should set Failed helper.");
        }
    }

    private static void AssertStackDiagnosticShape(FairyGuiUiFormStackDiagnostic diagnostic)
    {
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!diagnostic.BlocksCoreBoot, "UIForm stack diagnostics must not block reusable Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), "Stack diagnostics should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Stack diagnostics should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-013"), "Stack diagnostics should trace UI contract boundary.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "Stack diagnostics should trace actionable setup diagnostics.");
        TestAssert.True(diagnostic.SuggestedAction.Label.Contains("UIForm stack", StringComparison.Ordinal), "Stack diagnostics should include an action label.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.DocumentPath), "Stack diagnostics should link evidence or story docs.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static IReadOnlyList<Type> PlainStackPayloadTypes()
    {
        return
        [
            typeof(FairyGuiUiFormStack),
            typeof(FairyGuiUiFormLayerPolicy),
            typeof(FairyGuiUiFormLayerPolicyRule),
            typeof(FairyGuiUiFormLayerRole),
            typeof(FairyGuiUiFormStackOperation),
            typeof(FairyGuiUiFormStackOperationStatus),
            typeof(FairyGuiUiFormStackOpenRequest),
            typeof(FairyGuiUiFormStackEntry),
            typeof(FairyGuiUiFormStackOperationResult),
            typeof(FairyGuiUiFormStackDiagnostic)
        ];
    }

    private static IEnumerable<string> StackSourceFiles()
    {
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormStack.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormStackModels.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormLayerPolicy.cs");
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in payloadType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static void AssertNoForbiddenRuntimeType(Type owner, Type type)
    {
        foreach (var candidate in FlattenType(type))
        {
            var effectiveType = Nullable.GetUnderlyingType(candidate) ?? candidate;
            TestAssert.True(
                !typeof(Godot.GodotObject).IsAssignableFrom(effectiveType),
                $"{owner.Name} exposes Godot object type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("Godot.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes Godot namespace type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("FairyGUI.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes FairyGUI namespace type {effectiveType.FullName}.");
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        yield return effectiveType;

        if (effectiveType.HasElementType && effectiveType.GetElementType() is { } elementType)
        {
            foreach (var nested in FlattenType(elementType))
            {
                yield return nested;
            }
        }

        if (effectiveType.IsGenericType)
        {
            foreach (var argument in effectiveType.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("res://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("/Users/", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("PackedScene(", StringComparison.OrdinalIgnoreCase),
            $"Value should stay sanitized, got: {value}");
    }
}
