using GameFrameworkAtGodot.Core;

internal static class CameraEventDiagnosticsTests
{
    public static void FallbackCameraServicePublishesCommandFailedEvents()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var eventBus = root.GetService<IEventBus>();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var camera = root.GetService<ICameraService>();
        var owner = new object();
        var events = new List<CameraCommandFailedEvent>();

        eventBus.Subscribe<CameraCommandFailedEvent>(owner, events.Add);

        var invalidCamera = camera.ActivateAsync("Camera.Bad", null, CancellationToken.None).GetAwaiter().GetResult();
        var missingAdapter = camera.ActivateAsync("camera.default.main", null, CancellationToken.None).GetAwaiter().GetResult();
        var invalidTarget = camera.FollowAsync("target/player", null, CancellationToken.None).GetAwaiter().GetResult();
        var missingAdapterFollow = camera.FollowAsync("target.player", null, CancellationToken.None).GetAwaiter().GetResult();
        var move = camera.MoveToAsync(CameraPose.Origin, null, CancellationToken.None).GetAwaiter().GetResult();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var cancelled = camera.ClearTargetAsync(cts.Token).GetAwaiter().GetResult();

        TestAssert.Equal(CameraCommandStatus.InvalidCameraKey, invalidCamera.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, missingAdapter.Status);
        TestAssert.Equal(CameraCommandStatus.InvalidTargetKey, invalidTarget.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, missingAdapterFollow.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, move.Status);
        TestAssert.Equal(CameraCommandStatus.Cancelled, cancelled.Status);
        TestAssert.Equal(6, events.Count);

        AssertEvent(events[0], "activate", CameraCommandStatus.InvalidCameraKey, "gf.camera.key.invalid", "[redacted]", targetKey: null);
        AssertEvent(events[1], "activate", CameraCommandStatus.FallbackUnavailable, "gf.camera.adapter.unavailable", "camera.default.main", targetKey: null);
        AssertEvent(events[2], "follow", CameraCommandStatus.InvalidTargetKey, "gf.camera.target.invalid", cameraKey: null, "[redacted]");
        AssertEvent(events[3], "follow", CameraCommandStatus.FallbackUnavailable, "gf.camera.adapter.unavailable", cameraKey: null, "target.player");
        AssertEvent(events[4], "move_to", CameraCommandStatus.FallbackUnavailable, "gf.camera.adapter.unavailable", cameraKey: null, targetKey: null);
        AssertEvent(events[5], "clear_target", CameraCommandStatus.Cancelled, "gf.camera.cancelled", cameraKey: null, targetKey: null);

        AssertDiagnostic(diagnostics, "gf.camera.key.invalid");
        AssertDiagnostic(diagnostics, "gf.camera.target.invalid");
        AssertDiagnostic(diagnostics, "gf.camera.adapter.unavailable");
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.camera.adapter.unavailable"));

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void CameraTypedEventsCarryPlainPayloadsThroughEventBus()
    {
        var (bus, _) = CreateBus();
        var owner = new object();
        var order = new List<string>();
        var pose = new CameraPose(10f, 20f, 0f, 0f, 0f, 0f, 1.25f);

        bus.Subscribe<CameraActivatedEvent>(owner, evt =>
        {
            order.Add("activated");
            TestAssert.Equal("camera.default.main", evt.CameraKey);
            TestAssert.Equal("target.player", evt.TargetKey);
            TestAssert.Equal(pose, evt.Pose);
        });
        bus.Subscribe<CameraTargetChangedEvent>(owner, evt =>
        {
            order.Add("target");
            TestAssert.Equal("camera.default.main", evt.CameraKey);
            TestAssert.Equal("target.player", evt.PreviousTargetKey);
            TestAssert.Equal("target.enemy", evt.TargetKey);
            TestAssert.Equal("gf.camera.target.changed", evt.DiagnosticCode);
        });
        bus.Subscribe<CameraBlendCompletedEvent>(owner, evt =>
        {
            order.Add("blend-complete");
            TestAssert.Equal("camera.default.main", evt.CameraKey);
            TestAssert.Equal("target.enemy", evt.TargetKey);
        });
        bus.Subscribe<CameraBlendFailedEvent>(owner, evt =>
        {
            order.Add("blend-failed");
            TestAssert.Equal(CameraCommandStatus.TransitionFailed, evt.Status);
            TestAssert.Equal("gf.camera.transition_failed", evt.ErrorCode);
        });
        bus.Subscribe<CameraShakeCompletedEvent>(owner, evt =>
        {
            order.Add("shake-complete");
            TestAssert.Equal("shake.default.small", evt.ShakeKey);
            TestAssert.Equal("camera.default.main", evt.CameraKey);
        });
        bus.Subscribe<CameraShakeFailedEvent>(owner, evt =>
        {
            order.Add("shake-failed");
            TestAssert.Equal(CameraCommandStatus.AdapterUnavailable, evt.Status);
            TestAssert.Equal("gf.camera.adapter.unavailable", evt.ErrorCode);
        });
        bus.Subscribe<CameraCommandFailedEvent>(owner, evt =>
        {
            order.Add("command-failed");
            TestAssert.Equal("follow", evt.CommandName);
            TestAssert.Equal(CameraCommandStatus.TargetMissing, evt.Status);
            TestAssert.Equal("gf.camera.target_missing", evt.ErrorCode);
            TestAssert.True(evt.Actions.Count > 0, "Command failure event should include remediation actions.");
        });

        bus.Publish(new CameraActivatedEvent("camera.default.main", "target.player", pose, TimeSpan.FromMilliseconds(1)));
        bus.Publish(new CameraTargetChangedEvent("camera.default.main", "target.player", "target.enemy", "gf.camera.target.changed", "Target changed."));
        bus.Publish(new CameraBlendCompletedEvent("camera.default.main", "target.enemy", pose, TimeSpan.FromMilliseconds(2)));
        bus.Publish(new CameraBlendFailedEvent("camera.default.main", "target.enemy", CameraCommandStatus.TransitionFailed, "gf.camera.transition_failed", "Blend failed.", TimeSpan.FromMilliseconds(3)));
        bus.Publish(new CameraShakeCompletedEvent("shake.default.small", "camera.default.main", TimeSpan.FromMilliseconds(4)));
        bus.Publish(new CameraShakeFailedEvent("shake.default.small", "camera.default.main", CameraCommandStatus.AdapterUnavailable, "gf.camera.adapter.unavailable", "Shake adapter missing.", TimeSpan.FromMilliseconds(5)));
        bus.Publish(new CameraCommandFailedEvent(
            "follow",
            cameraKey: null,
            "target.enemy",
            CameraCommandStatus.TargetMissing,
            "gf.camera.target_missing",
            "Target does not exist.",
            [new FrameworkDiagnosticAction("Register target", "Register target.enemy before following.", command: null, documentPath: null)],
            TimeSpan.Zero));

        AssertSequence(order, "activated", "target", "blend-complete", "blend-failed", "shake-complete", "shake-failed", "command-failed");
        TestAssert.Equal(typeof(CameraCommandFailedEvent).FullName, bus.LastDispatchReport?.EventType);
        TestAssert.Equal(1, bus.LastDispatchReport?.HandlerCount);
        TestAssert.Equal(0, bus.LastDispatchReport?.FailureCount);
    }

    public static void DuplicateCameraEventSubscriptionDiagnosticsRemainDeterministic()
    {
        var (bus, diagnostics) = CreateBus();
        var owner = new object();
        Action<CameraCommandFailedEvent> handler = _ => { };

        bus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "camera-command-failed"));
        TestAssert.Throws<InvalidOperationException>(
            () => bus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "camera-command-failed")));

        var matches = diagnostics.Recent().Where(record => record.Code == "gf.event.duplicate_subscription").ToArray();
        TestAssert.Equal(1, matches.Length);
        TestAssert.Equal("GF-EVENT", matches[0].SystemId);
        TestAssert.Equal(typeof(CameraCommandFailedEvent).FullName, matches[0].Context["event_type"]);
        TestAssert.Equal("camera-command-failed", matches[0].Context["diagnostic_name"]);
        TestAssert.True(matches[0].Actions.Count > 0, "Duplicate subscription diagnostics should remain actionable.");
    }

    private static (EventBus Bus, DiagnosticsService Diagnostics) CreateBus()
    {
        var diagnostics = new DiagnosticsService();
        var bus = new EventBus();
        bus.InitializeAsync(new FrameworkContext(new ServiceRegistry(), diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return (bus, diagnostics);
    }

    private static void AssertEvent(
        CameraCommandFailedEvent evt,
        string commandName,
        CameraCommandStatus status,
        string errorCode,
        string? cameraKey,
        string? targetKey)
    {
        TestAssert.Equal(commandName, evt.CommandName);
        TestAssert.Equal(status, evt.Status);
        TestAssert.Equal(errorCode, evt.ErrorCode);
        TestAssert.Equal(cameraKey, evt.CameraKey);
        TestAssert.Equal(targetKey, evt.TargetKey);
        TestAssert.True(evt.Actions.Count > 0, "Camera command failure events should include remediation actions.");
        TestAssert.True(evt.Elapsed >= TimeSpan.Zero, "Camera command failure elapsed should not be negative.");
    }

    private static void AssertDiagnostic(IDiagnosticsService diagnostics, string code)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-CAMERA", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Camera diagnostics should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Camera diagnostics should include remediation actions.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), "Camera diagnostics should link ADR-0009.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-012"),
            "Camera diagnostics should link the camera traceability id.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"),
            "Camera diagnostics should link the actionable diagnostics traceability id.");
    }

    private static int CountDiagnostics(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Count(record => record.Code == code);
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }
}
