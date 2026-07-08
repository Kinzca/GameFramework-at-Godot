using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ObjectPoolServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "PackedScene",
        "GodotObject",
        "Variant",
        "ProjectDefault",
        "FairyGUI",
        "SoundManager",
        "InputHelper",
        "PhantomCamera",
        "res://"
    ];

    public static void ObjectPoolContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IObjectPoolService)), "IObjectPoolService should be lifecycle-compatible.");
        RequireProperty(typeof(IObjectPoolService), nameof(IObjectPoolService.FallbackStatus), typeof(PoolFallbackStatus));
        RequireProperty(typeof(IObjectPoolService), nameof(IObjectPoolService.Snapshots), typeof(IReadOnlyList<PoolSnapshot>));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.RegisterPool), typeof(PoolCommandResult), typeof(ObjectPoolDescriptor));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.PrewarmAsync), typeof(Task<PoolCommandResult>), typeof(string), typeof(int), typeof(PoolWarmupOptions), typeof(CancellationToken));
        RequireGenericMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.Rent), typeof(PoolRentResult<>), typeof(string), typeof(PoolRentOptions));
        RequireGenericMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.Return), typeof(PoolReturnResult), typeof(PoolLease<>), typeof(PoolReturnOptions));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.ReturnOwner), typeof(PoolCommandResult), typeof(string), typeof(PoolReturnOptions));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.TryGetSnapshot), typeof(bool), typeof(string), typeof(PoolSnapshot).MakeByRefType());
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.GetAllSnapshots), typeof(IReadOnlyList<PoolSnapshot>));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.Trim), typeof(PoolCommandResult), typeof(string), typeof(PoolTrimOptions));
        RequireMethod(typeof(IObjectPoolService), nameof(IObjectPoolService.DisposePool), typeof(PoolCommandResult), typeof(string), typeof(PoolDisposeOptions));

        RequireProperty(typeof(PoolId), nameof(PoolId.Value), typeof(string));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.PoolId), typeof(string));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.Kind), typeof(PoolObjectKind));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.ItemType), typeof(Type));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.ResourceKey), typeof(string));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.InitialCapacity), typeof(int));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.MaxCapacity), typeof(int));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.OverflowPolicy), typeof(PoolOverflowPolicy));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.ResetPolicy), typeof(PoolResetPolicy));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.ParentPolicy), typeof(PoolParentPolicy));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.RequiredForCoreBoot), typeof(bool));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.Category), typeof(FrameworkPackageCategory));
        RequireProperty(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.ReadyPolicy), typeof(PoolReadyPolicy));
        RequireProperty(typeof(PoolHandle), nameof(PoolHandle.PoolId), typeof(string));
        RequireProperty(typeof(PoolHandle), nameof(PoolHandle.ItemId), typeof(long));
        RequireProperty(typeof(PoolHandle), nameof(PoolHandle.Generation), typeof(int));
        RequireProperty(typeof(PoolHandle), nameof(PoolHandle.IsValid), typeof(bool));
        RequireProperty(typeof(PoolLease<PooledTestItem>), nameof(PoolLease<PooledTestItem>.Handle), typeof(PoolHandle));
        RequireProperty(typeof(PoolLease<PooledTestItem>), nameof(PoolLease<PooledTestItem>.Instance), typeof(PooledTestItem));
        RequireProperty(typeof(PoolLease<PooledTestItem>), nameof(PoolLease<PooledTestItem>.OwnerId), typeof(string));
        RequireProperty(typeof(PoolLease<PooledTestItem>), nameof(PoolLease<PooledTestItem>.IsTransientUnpooled), typeof(bool));
        RequireMethod(typeof(IPooledObject), nameof(IPooledObject.OnRent), typeof(void), typeof(PoolRentContext));
        RequireMethod(typeof(IPooledObject), nameof(IPooledObject.TryResetOnReturn), typeof(bool), typeof(PoolReturnContext));
        RequireProperty(typeof(PoolRentContext), nameof(PoolRentContext.PoolId), typeof(string));
        RequireProperty(typeof(PoolRentContext), nameof(PoolRentContext.Handle), typeof(PoolHandle));
        RequireProperty(typeof(PoolRentContext), nameof(PoolRentContext.OwnerId), typeof(string));
        RequireProperty(typeof(PoolRentContext), nameof(PoolRentContext.IsTransientUnpooled), typeof(bool));
        RequireProperty(typeof(PoolRentContext), nameof(PoolRentContext.Reason), typeof(string));
        RequireProperty(typeof(PoolReturnContext), nameof(PoolReturnContext.PoolId), typeof(string));
        RequireProperty(typeof(PoolReturnContext), nameof(PoolReturnContext.Handle), typeof(PoolHandle));
        RequireProperty(typeof(PoolReturnContext), nameof(PoolReturnContext.OwnerId), typeof(string));
        RequireProperty(typeof(PoolReturnContext), nameof(PoolReturnContext.Reason), typeof(PoolReturnReason));
        RequireProperty(typeof(PoolReturnContext), nameof(PoolReturnContext.IsTransientUnpooled), typeof(bool));
        RequireProperty(typeof(PoolRentOptions), nameof(PoolRentOptions.OwnerId), typeof(string));
        RequireProperty(typeof(PoolRentOptions), nameof(PoolRentOptions.ParentHint), typeof(string));
        RequireProperty(typeof(PoolRentOptions), nameof(PoolRentOptions.AllowExpansion), typeof(bool));
        RequireProperty(typeof(PoolRentOptions), nameof(PoolRentOptions.Reason), typeof(string));
        RequireProperty(typeof(PoolReturnOptions), nameof(PoolReturnOptions.Reason), typeof(PoolReturnReason));
        RequireProperty(typeof(PoolReturnOptions), nameof(PoolReturnOptions.AllowRetireOnResetFailure), typeof(bool));
        RequireProperty(typeof(PoolWarmupOptions), nameof(PoolWarmupOptions.MaxCreatePerFrame), typeof(int));
        RequireProperty(typeof(PoolWarmupOptions), nameof(PoolWarmupOptions.BudgetPerFrame), typeof(TimeSpan));
        RequireProperty(typeof(PoolWarmupOptions), nameof(PoolWarmupOptions.RunDuringGameplayPause), typeof(bool));
        RequireProperty(typeof(PoolTrimOptions), nameof(PoolTrimOptions.TargetAvailableCount), typeof(int));
        RequireProperty(typeof(PoolTrimOptions), nameof(PoolTrimOptions.MaxDisposePerFrame), typeof(int));
        RequireProperty(typeof(PoolTrimOptions), nameof(PoolTrimOptions.Reason), typeof(string));
        RequireProperty(typeof(PoolDisposeOptions), nameof(PoolDisposeOptions.Reason), typeof(PoolReturnReason));
        RequireProperty(typeof(PoolDisposeOptions), nameof(PoolDisposeOptions.AllowRentedItemsToReturnLater), typeof(bool));
        RequirePoolSnapshotProperties();
        RequireResultProperties();

        var descriptor = new ObjectPoolDescriptor(
            " pool.test.item ",
            PoolObjectKind.ManagedObject,
            typeof(PooledTestItem),
            resourceKey: null,
            initialCapacity: 2,
            maxCapacity: 4,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.TryResetOnReturn,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core);
        var handle = new PoolHandle("pool.test.item", itemId: 1, generation: 1);
        var lease = new PoolLease<PooledTestItem>(handle, new PooledTestItem(), "procedure.boot", isTransientUnpooled: false);
        var rent = PoolRentResult<PooledTestItem>.Rented("pool.test.item", lease);
        var returned = PoolReturnResult.Returned(handle, "procedure.boot", PoolReturnReason.Completed);
        var snapshot = new PoolSnapshot(
            "pool.test.item",
            PoolObjectKind.ManagedObject,
            PoolState.Ready,
            availableCount: 1,
            rentedCount: 1,
            capacity: 2,
            maxCapacity: 4,
            highWaterMark: 1,
            totalCreated: 2,
            totalRetired: 0,
            rentMisses: 0,
            invalidReturns: 0,
            ownerCount: 1,
            leakCandidateCount: 0);

        TestAssert.Equal("pool.test.item", descriptor.PoolId);
        TestAssert.Equal("pool.test.item", handle.PoolId);
        TestAssert.True(handle.IsValid, "Pool handles with pool id, item id, and generation should be valid.");
        TestAssert.Equal("procedure.boot", lease.OwnerId);
        TestAssert.True(rent.Succeeded, "Rented pool results should report success.");
        TestAssert.True(returned.Succeeded, "Returned pool results should report success.");
        TestAssert.Equal(2, snapshot.Capacity);
        TestAssert.Equal(1, snapshot.OwnerCount);
        TestAssert.True(PoolId.TryNormalize("pool.default.ui.toast", out var normalizedPoolId), "Framework pool ids should accept dotted lowercase ids.");
        TestAssert.Equal("pool.default.ui.toast", normalizedPoolId);
        TestAssert.True(!PoolId.TryNormalize("res://pool.tscn", out _), "Pool ids must not accept raw resource paths.");
        TestAssert.True(!PoolRentOptions.TryNormalizeOwner("Procedure.Boot", out _), "Owner ids should reject uppercase values.");

        foreach (var type in ObjectPoolPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void ObjectPoolOptionsAndResultsRejectInvalidInvariants()
    {
        RequireNoPublicSetter(typeof(ObjectPoolDescriptor), nameof(ObjectPoolDescriptor.PoolId));
        RequireNoPublicSetter(typeof(PoolCommandResult), nameof(PoolCommandResult.Status));
        RequireNoPublicSetter(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.Status));
        RequireNoPublicSetter(typeof(PoolReturnResult), nameof(PoolReturnResult.Status));
        RequireNoPublicSetter(typeof(PoolSnapshot), nameof(PoolSnapshot.State));

        var handle = new PoolHandle("pool.test.item", itemId: 1, generation: 1);
        var lease = new PoolLease<PooledTestItem>(handle, new PooledTestItem(), ownerId: null, isTransientUnpooled: false);
        var registered = PoolCommandResult.Registered("pool.test.item");
        var fallback = PoolCommandResult.FallbackUnavailable("pool.test.item");
        var invalidPoolId = PoolCommandResult.InvalidPoolId("Pool.Bad");
        var rentFallback = PoolRentResult<PooledTestItem>.FallbackUnavailable("pool.test.item");
        var invalidRentPoolId = PoolRentResult<PooledTestItem>.InvalidPoolId("Pool.Bad");
        var invalidLease = PoolReturnResult.InvalidLease(PoolReturnReason.Completed);
        var rentHookFailed = PoolRentResult<PooledTestItem>.HookFailed("pool.test.item");
        var returnHookFailed = PoolReturnResult.HookFailed(handle, null, PoolReturnReason.Completed);

        TestAssert.True(registered.Succeeded, "Registered command results should be successful.");
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, fallback.Status);
        TestAssert.Equal("gf.pool.service.unavailable", fallback.ErrorCode);
        TestAssert.Equal(PoolCommandStatus.InvalidPoolId, invalidPoolId.Status);
        TestAssert.Equal("[redacted]", invalidPoolId.PoolId);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, rentFallback.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidPoolId, invalidRentPoolId.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, invalidLease.Status);
        TestAssert.Equal(PoolCommandStatus.HookFailed, rentHookFailed.Status);
        TestAssert.Equal("gf.pool.hook.failed", rentHookFailed.ErrorCode);
        TestAssert.Equal(PoolCommandStatus.HookFailed, returnHookFailed.Status);
        TestAssert.Equal("gf.pool.hook.failed", returnHookFailed.ErrorCode);
        TestAssert.True(!rentFallback.Succeeded, "Fallback rent results should not claim a lease.");
        TestAssert.True(!rentHookFailed.Succeeded, "Hook-failed rent results should not claim success.");
        TestAssert.True(!returnHookFailed.Succeeded, "Hook-failed return results should not claim success.");

        TestAssert.Throws<ArgumentException>(() => new PoolId("Pool.Bad"));
        TestAssert.Throws<ArgumentException>(() => new PoolId("res://pool.tscn"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new PoolHandle("pool.test.item", itemId: 0, generation: 1));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new PoolHandle("pool.test.item", itemId: 1, generation: 0));
        TestAssert.Throws<ArgumentException>(() => new PoolLease<PooledTestItem>(handle, new PooledTestItem(), "Procedure.Boot", isTransientUnpooled: false));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new ObjectPoolDescriptor(
            "pool.test.item",
            PoolObjectKind.ManagedObject,
            typeof(PooledTestItem),
            resourceKey: null,
            initialCapacity: -1,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new ObjectPoolDescriptor(
            "pool.test.item",
            PoolObjectKind.ManagedObject,
            typeof(PooledTestItem),
            resourceKey: null,
            initialCapacity: 2,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core));
        TestAssert.Throws<ArgumentException>(() => new ObjectPoolDescriptor(
            "pool.test.item",
            PoolObjectKind.SceneNode,
            typeof(PooledTestItem),
            resourceKey: "res://scenes/item.tscn",
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.AdapterControlled,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core));
        TestAssert.Throws<ArgumentException>(() => new ObjectPoolDescriptor(
            "pool.test.value",
            PoolObjectKind.ManagedObject,
            typeof(int),
            resourceKey: null,
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core));
        TestAssert.Throws<ArgumentException>(() => new PoolRentResult<PooledTestItem>(
            PoolCommandStatus.Rented,
            "pool.test.item",
            lease: null,
            typeof(PooledTestItem),
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolRentResult<PooledTestItem>(
            PoolCommandStatus.FallbackUnavailable,
            "pool.test.item",
            lease,
            typeof(PooledTestItem),
            "gf.pool.invalid",
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolCommandResult(
            PoolCommandStatus.Registered,
            "pool.test.item",
            affectedCount: 0,
            "gf.pool.invalid_success",
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolCommandResult(
            PoolCommandStatus.Registered,
            "Pool.Bad",
            affectedCount: 0,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolRentResult<PooledTestItem>(
            PoolCommandStatus.Rented,
            "Pool.Bad",
            lease,
            typeof(PooledTestItem),
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolRentResult<PooledTestItem>(
            PoolCommandStatus.Rented,
            "pool.other.item",
            lease,
            typeof(PooledTestItem),
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolReturnResult(
            PoolCommandStatus.Returned,
            "pool.test.item",
            handle: null,
            ownerId: null,
            PoolReturnReason.Completed,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolReturnResult(
            PoolCommandStatus.Returned,
            "Pool.Bad",
            handle,
            ownerId: null,
            PoolReturnReason.Completed,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new PoolReturnResult(
            PoolCommandStatus.Returned,
            "pool.other.item",
            handle,
            ownerId: null,
            PoolReturnReason.Completed,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new PoolWarmupOptions(maxCreatePerFrame: 0));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new PoolTrimOptions(targetAvailableCount: -1));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new PoolSnapshot(
            "pool.test.item",
            PoolObjectKind.ManagedObject,
            PoolState.Ready,
            availableCount: -1,
            rentedCount: 0,
            capacity: 0,
            maxCapacity: 0,
            highWaterMark: 0,
            totalCreated: 0,
            totalRetired: 0,
            rentMisses: 0,
            invalidReturns: 0,
            ownerCount: 0,
            leakCandidateCount: 0));
    }

    public static void FallbackObjectPoolServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackObjectPoolService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IObjectPoolService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var descriptor = CreateDescriptor();
        var handle = new PoolHandle("pool.test.item", itemId: 1, generation: 1);
        var lease = new PoolLease<PooledTestItem>(handle, new PooledTestItem(), "procedure.boot", isTransientUnpooled: false);
        var register = service.RegisterPool(descriptor);
        var registerNull = service.RegisterPool(null!);
        var prewarm = service.PrewarmAsync("pool.test.item", 2, new PoolWarmupOptions(), CancellationToken.None).GetAwaiter().GetResult();
        var invalidPrewarm = service.PrewarmAsync("Pool.Bad", 1, cancellationToken: CancellationToken.None).GetAwaiter().GetResult();
        var invalidCount = service.PrewarmAsync("pool.test.item", -1, cancellationToken: CancellationToken.None).GetAwaiter().GetResult();
        var rent = service.Rent<PooledTestItem>("pool.test.item", new PoolRentOptions("procedure.boot"));
        var invalidRent = service.Rent<PooledTestItem>("Pool.Bad");
        var returned = service.Return(lease, new PoolReturnOptions());
        var invalidReturn = service.Return<PooledTestItem>(null!, new PoolReturnOptions());
        var owner = service.ReturnOwner("procedure.boot", new PoolReturnOptions(PoolReturnReason.OwnerCleanup));
        var invalidOwner = service.ReturnOwner("Procedure.Boot");
        var trim = service.Trim("pool.test.item", new PoolTrimOptions());
        var dispose = service.DisposePool("pool.test.item", new PoolDisposeOptions());
        var found = service.TryGetSnapshot("pool.test.item", out var snapshot);

        TestAssert.Equal(PoolFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(0, service.Snapshots.Count);
        TestAssert.Equal(0, service.GetAllSnapshots().Count);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, register.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, registerNull.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, prewarm.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidPoolId, invalidPrewarm.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidCount, invalidCount.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, rent.Status);
        TestAssert.True(rent.Lease is null, "Fallback object-pool rent should not expose a fake lease.");
        TestAssert.Equal(PoolCommandStatus.InvalidPoolId, invalidRent.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, returned.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, invalidReturn.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, owner.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidOwner, invalidOwner.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, trim.Status);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, dispose.Status);
        TestAssert.True(!found, "Fallback object-pool service should not claim snapshots.");
        TestAssert.True(snapshot is null, "Fallback snapshot query should not expose fake pool state.");

        AssertDiagnostic(diagnostics, "gf.pool.service.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.pool.descriptor.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.pool.id.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.pool.count.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertInvalidOwnerDiagnostic(diagnostics, "Procedure.Boot");
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.pool.count.invalid"));

        _ = service.PrewarmAsync("pool.test.item", -1, cancellationToken: CancellationToken.None).GetAwaiter().GetResult();
        _ = service.Rent<PooledTestItem>("pool.test.item");

        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.pool.count.invalid"));
    }

    public static void ObjectPoolContractSourceAvoidsGodotAndMiddlewareLeakage()
    {
        foreach (var path in ObjectPoolContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden object-pool boundary token {token}.");
            }
        }
    }

    internal static ObjectPoolDescriptor CreateDescriptor()
    {
        return new ObjectPoolDescriptor(
            "pool.test.item",
            PoolObjectKind.ManagedObject,
            typeof(PooledTestItem),
            resourceKey: null,
            initialCapacity: 1,
            maxCapacity: 4,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.TryResetOnReturn,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core);
    }

    private static void RequirePoolSnapshotProperties()
    {
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.PoolId), typeof(string));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.Kind), typeof(PoolObjectKind));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.State), typeof(PoolState));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.AvailableCount), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.RentedCount), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.Capacity), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.MaxCapacity), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.HighWaterMark), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.TotalCreated), typeof(long));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.TotalRetired), typeof(long));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.RentMisses), typeof(long));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.InvalidReturns), typeof(long));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.OwnerCount), typeof(int));
        RequireProperty(typeof(PoolSnapshot), nameof(PoolSnapshot.LeakCandidateCount), typeof(int));
    }

    private static void RequireResultProperties()
    {
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.Succeeded), typeof(bool));
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.Status), typeof(PoolCommandStatus));
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.PoolId), typeof(string));
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.AffectedCount), typeof(int));
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.ErrorCode), typeof(string));
        RequireProperty(typeof(PoolCommandResult), nameof(PoolCommandResult.Message), typeof(string));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.Succeeded), typeof(bool));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.Status), typeof(PoolCommandStatus));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.PoolId), typeof(string));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.Lease), typeof(PoolLease<PooledTestItem>));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.RequestedType), typeof(Type));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.ErrorCode), typeof(string));
        RequireProperty(typeof(PoolRentResult<PooledTestItem>), nameof(PoolRentResult<PooledTestItem>.Message), typeof(string));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.Succeeded), typeof(bool));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.Status), typeof(PoolCommandStatus));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.PoolId), typeof(string));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.Handle), typeof(PoolHandle));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.OwnerId), typeof(string));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.Reason), typeof(PoolReturnReason));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.ErrorCode), typeof(string));
        RequireProperty(typeof(PoolReturnResult), nameof(PoolReturnResult.Message), typeof(string));
    }

    private static IEnumerable<Type> ObjectPoolPublicTypes()
    {
        yield return typeof(IObjectPoolService);
        yield return typeof(PoolId);
        yield return typeof(ObjectPoolDescriptor);
        yield return typeof(PoolObjectKind);
        yield return typeof(PoolState);
        yield return typeof(PooledItemState);
        yield return typeof(PoolOverflowPolicy);
        yield return typeof(PoolResetPolicy);
        yield return typeof(PoolParentPolicy);
        yield return typeof(PoolReadyPolicy);
        yield return typeof(PoolFallbackStatus);
        yield return typeof(PoolCommandStatus);
        yield return typeof(PoolReturnReason);
        yield return typeof(PoolHandle);
        yield return typeof(PoolLease<PooledTestItem>);
        yield return typeof(IPooledObject);
        yield return typeof(PoolRentContext);
        yield return typeof(PoolReturnContext);
        yield return typeof(PoolRentOptions);
        yield return typeof(PoolReturnOptions);
        yield return typeof(PoolWarmupOptions);
        yield return typeof(PoolTrimOptions);
        yield return typeof(PoolDisposeOptions);
        yield return typeof(PoolSnapshot);
        yield return typeof(PoolCommandResult);
        yield return typeof(PoolRentResult<PooledTestItem>);
        yield return typeof(PoolReturnResult);
        yield return typeof(PoolRegisteredEvent);
        yield return typeof(PoolPrewarmStartedEvent);
        yield return typeof(PoolPrewarmCompletedEvent);
        yield return typeof(PoolRentFailedEvent);
        yield return typeof(PoolItemRentedEvent);
        yield return typeof(PoolItemReturnedEvent);
        yield return typeof(PoolItemRetiredEvent);
        yield return typeof(PoolLeakDetectedEvent);
        yield return typeof(PoolDisposedEvent);
        yield return typeof(ObjectPoolService);
        yield return typeof(FallbackObjectPoolService);
    }

    private static IEnumerable<string> ObjectPoolContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IObjectPoolService.cs"),
            Path.Combine(runtime, "PoolId.cs"),
            Path.Combine(runtime, "ObjectPoolDescriptor.cs"),
            Path.Combine(runtime, "PoolObjectKind.cs"),
            Path.Combine(runtime, "PoolState.cs"),
            Path.Combine(runtime, "PooledItemState.cs"),
            Path.Combine(runtime, "PoolOverflowPolicy.cs"),
            Path.Combine(runtime, "PoolResetPolicy.cs"),
            Path.Combine(runtime, "PoolParentPolicy.cs"),
            Path.Combine(runtime, "PoolReadyPolicy.cs"),
            Path.Combine(runtime, "PoolFallbackStatus.cs"),
            Path.Combine(runtime, "PoolCommandStatus.cs"),
            Path.Combine(runtime, "PoolReturnReason.cs"),
            Path.Combine(runtime, "PoolHandle.cs"),
            Path.Combine(runtime, "PoolLease.cs"),
            Path.Combine(runtime, "IPooledObject.cs"),
            Path.Combine(runtime, "PoolRentContext.cs"),
            Path.Combine(runtime, "PoolReturnContext.cs"),
            Path.Combine(runtime, "PoolRentOptions.cs"),
            Path.Combine(runtime, "PoolReturnOptions.cs"),
            Path.Combine(runtime, "PoolWarmupOptions.cs"),
            Path.Combine(runtime, "PoolTrimOptions.cs"),
            Path.Combine(runtime, "PoolDisposeOptions.cs"),
            Path.Combine(runtime, "PoolSnapshot.cs"),
            Path.Combine(runtime, "PoolCommandResult.cs"),
            Path.Combine(runtime, "PoolRentResult.cs"),
            Path.Combine(runtime, "PoolReturnResult.cs"),
            Path.Combine(runtime, "PoolLifecycleEvents.cs"),
            Path.Combine(runtime, "ObjectPoolService.cs"),
            Path.Combine(runtime, "FallbackObjectPoolService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-POOL", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Object-pool fallback diagnostics should include an actionable remediation.");
        return diagnostic;
    }

    private static void AssertInvalidOwnerDiagnostic(IDiagnosticsService diagnostics, string rejectedOwnerId)
    {
        var diagnostic = diagnostics.Recent().Single(record =>
            record.Code == "gf.pool.owner.invalid" &&
            record.Context.TryGetValue("rejected_owner_id", out var actualRejectedOwnerId) &&
            actualRejectedOwnerId == rejectedOwnerId);

        TestAssert.Equal("GF-POOL", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Invalid owner diagnostics should not block Core boot.");
        TestAssert.True(diagnostic.Context.TryGetValue("owner_id", out var ownerId), "Invalid owner diagnostics should include an owner_id field.");
        TestAssert.Equal(string.Empty, ownerId);
        TestAssert.True(diagnostic.Actions.Count > 0, "Invalid owner diagnostics should include an actionable remediation.");
    }

    private static int CountDiagnostics(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Count(record => record.Code == code);
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                !candidate.IsGenericMethodDefinition &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => NormalizeParameterType(parameter.ParameterType))
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static MethodInfo RequireGenericMethod(Type owner, string name, Type returnGenericType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.IsGenericMethodDefinition &&
                ReturnTypeMatches(candidate.ReturnType, returnGenericType) &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => NormalizeParameterType(parameter.ParameterType))
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved generic signature.");
        return method!;
    }

    private static bool ReturnTypeMatches(Type actualReturnType, Type expectedReturnType)
    {
        return expectedReturnType.IsGenericTypeDefinition
            ? actualReturnType.IsGenericType && actualReturnType.GetGenericTypeDefinition() == expectedReturnType
            : actualReturnType == expectedReturnType;
    }

    private static Type NormalizeParameterType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        return normalized.IsGenericType ? normalized.GetGenericTypeDefinition() : normalized;
    }

    private static void RequireNoPublicSetter(Type owner, string name)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        TestAssert.True(property!.SetMethod is null, $"{owner.Name}.{name} should not expose a public setter.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("PackedScene", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GodotObject", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Variant", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }

    internal sealed class PooledTestItem
    {
    }
}
