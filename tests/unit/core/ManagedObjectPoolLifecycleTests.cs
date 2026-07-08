using GameFrameworkAtGodot.Core;

internal static class ManagedObjectPoolLifecycleTests
{
    private static readonly string[] ForbiddenHotPathTokens =
    [
        "ResourceLoader",
        "LoadResource",
        "PackedScene",
        "using Godot",
        "GodotObject",
        "ProjectDefault",
        "res://",
        "GetService<"
    ];

    public static void ManagedDescriptorRegistrationValidatesCapacityResetAndDuplicates()
    {
        var service = new ObjectPoolService();
        var valid = CreateDescriptor("pool.managed.valid", typeof(TrackedPooledItem), initialCapacity: 0, maxCapacity: 2);
        var register = service.RegisterPool(valid);
        var duplicate = service.RegisterPool(valid);
        var missingReset = service.RegisterPool(CreateDescriptor(
            "pool.managed.missing_reset",
            typeof(PlainPooledItem),
            initialCapacity: 0,
            maxCapacity: 1,
            resetPolicy: PoolResetPolicy.RequireResetOnReturn));
        var unsupportedKind = service.RegisterPool(new ObjectPoolDescriptor(
            "pool.managed.scene_node",
            PoolObjectKind.SceneNode,
            typeof(TrackedPooledItem),
            resourceKey: "scene.default.main_menu",
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.TryResetOnReturn,
            PoolParentPolicy.AdapterControlled,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core));
        var noPublicCtor = service.RegisterPool(CreateDescriptor("pool.managed.no_ctor", typeof(NoPublicConstructorItem), initialCapacity: 0, maxCapacity: 1));
        var zeroCapacity = service.RegisterPool(CreateDescriptor("pool.managed.zero", typeof(TrackedPooledItem), initialCapacity: 0, maxCapacity: 0));
        var zeroRent = service.Rent<TrackedPooledItem>("pool.managed.zero");

        TestAssert.Equal(PoolCommandStatus.Registered, register.Status);
        TestAssert.Equal(PoolCommandStatus.AlreadyRegistered, duplicate.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, missingReset.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, unsupportedKind.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, noPublicCtor.Status);
        TestAssert.Equal(PoolCommandStatus.Registered, zeroCapacity.Status);
        TestAssert.Equal(PoolCommandStatus.CapacityExhausted, zeroRent.Status);
        TestAssert.True(service.TryGetSnapshot("pool.managed.valid", out var snapshot), "Registered managed pool should expose a snapshot.");
        TestAssert.Equal(PoolState.Registered, snapshot.State);
        TestAssert.Equal(0, snapshot.AvailableCount);
        TestAssert.Equal(0, snapshot.Capacity);
        TestAssert.Equal(2, snapshot.MaxCapacity);

        TestAssert.Throws<ArgumentOutOfRangeException>(() => CreateDescriptor("pool.managed.bad_capacity", typeof(TrackedPooledItem), initialCapacity: 2, maxCapacity: 1));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => CreateDescriptor("pool.managed.negative", typeof(TrackedPooledItem), initialCapacity: -1, maxCapacity: 1));
    }

    public static void PrewarmRentReturnReusesManagedInstancesAndHooks()
    {
        var service = new ObjectPoolService();
        _ = service.RegisterPool(CreateDescriptor("pool.managed.reuse", typeof(TrackedPooledItem), initialCapacity: 2, maxCapacity: 3));

        var prewarm = service.PrewarmAsync("pool.managed.reuse", 2).GetAwaiter().GetResult();
        var firstRent = service.Rent<TrackedPooledItem>("pool.managed.reuse", new PoolRentOptions("procedure.boot", reason: "first-rent"));
        var firstLease = RequireLease(firstRent);
        var firstInstance = firstLease.Instance;
        var firstReturn = service.Return(firstLease);
        var secondRent = service.Rent<TrackedPooledItem>("pool.managed.reuse", new PoolRentOptions("procedure.boot", reason: "second-rent"));
        var secondLease = RequireLease(secondRent);
        var doubleReturn = service.Return(firstLease);
        var unknownReturn = service.Return(new PoolLease<TrackedPooledItem>(
            new PoolHandle("pool.managed.reuse", itemId: 999, generation: 1),
            new TrackedPooledItem(),
            ownerId: null,
            isTransientUnpooled: false));

        TestAssert.Equal(PoolCommandStatus.Warmed, prewarm.Status);
        TestAssert.Equal(2, prewarm.AffectedCount);
        TestAssert.Equal(PoolCommandStatus.Rented, firstRent.Status);
        TestAssert.Equal(PoolCommandStatus.Returned, firstReturn.Status);
        TestAssert.Equal(PoolCommandStatus.Rented, secondRent.Status);
        TestAssert.True(ReferenceEquals(firstInstance, secondLease.Instance), "Returned managed items should be reused after reset succeeds.");
        TestAssert.Equal(2, firstInstance.RentCount);
        TestAssert.Equal(1, firstInstance.ReturnResetCount);
        TestAssert.Equal(2, secondLease.Instance.RentCount);
        TestAssert.Equal(2, secondLease.Handle.Generation);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, doubleReturn.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, unknownReturn.Status);
        TestAssert.True(service.TryGetSnapshot("pool.managed.reuse", out var snapshot), "Managed pool should expose a snapshot after reuse.");
        TestAssert.Equal(PoolState.Ready, snapshot.State);
        TestAssert.Equal(1, snapshot.AvailableCount);
        TestAssert.Equal(1, snapshot.RentedCount);
        TestAssert.Equal(2, snapshot.Capacity);
        TestAssert.Equal(1, snapshot.HighWaterMark);
        TestAssert.Equal(2, snapshot.TotalCreated);
        TestAssert.Equal(2, snapshot.InvalidReturns);
    }

    public static void ResetFailureRetiresItemAndPreventsReuse()
    {
        var service = new ObjectPoolService();
        _ = service.RegisterPool(CreateDescriptor("pool.managed.reset_failure", typeof(TrackedPooledItem), initialCapacity: 1, maxCapacity: 1));
        _ = service.PrewarmAsync("pool.managed.reset_failure", 1).GetAwaiter().GetResult();

        var firstRent = service.Rent<TrackedPooledItem>("pool.managed.reset_failure");
        var firstLease = RequireLease(firstRent);
        var firstInstance = firstLease.Instance;
        firstInstance.FailNextReset = true;
        var returned = service.Return(firstLease);
        var secondRent = service.Rent<TrackedPooledItem>("pool.managed.reset_failure");
        var secondLease = RequireLease(secondRent);

        TestAssert.Equal(PoolCommandStatus.Returned, returned.Status);
        TestAssert.True(!ReferenceEquals(firstInstance, secondLease.Instance), "Reset-failed item should be retired and not reused.");
        TestAssert.True(firstInstance.Disposed, "Reset-failed item should be disposed when retired.");
        TestAssert.True(service.TryGetSnapshot("pool.managed.reset_failure", out var snapshot), "Managed pool should expose reset-failure snapshot.");
        TestAssert.Equal(2, snapshot.TotalCreated);
        TestAssert.Equal(1, snapshot.TotalRetired);
        TestAssert.Equal(0, snapshot.AvailableCount);
        TestAssert.Equal(1, snapshot.RentedCount);
        TestAssert.Equal(1, snapshot.Capacity);
        TestAssert.Equal(1, snapshot.RentMisses);
    }

    public static void HookExceptionsRetireItemsAndKeepSnapshotsStable()
    {
        RentThrowingPooledItem.ResetCounters();
        var service = new ObjectPoolService();
        _ = service.RegisterPool(CreateDescriptor("pool.managed.rent_hook_failure", typeof(RentThrowingPooledItem), initialCapacity: 0, maxCapacity: 1));
        _ = service.RegisterPool(CreateDescriptor("pool.managed.return_hook_failure", typeof(ReturnThrowingPooledItem), initialCapacity: 1, maxCapacity: 1));
        _ = service.PrewarmAsync("pool.managed.return_hook_failure", 1).GetAwaiter().GetResult();

        var rentHookFailure = service.Rent<RentThrowingPooledItem>(
            "pool.managed.rent_hook_failure",
            new PoolRentOptions("procedure.boot"));
        var returnLease = RequireLease(service.Rent<ReturnThrowingPooledItem>(
            "pool.managed.return_hook_failure",
            new PoolRentOptions("procedure.boot")));
        var returned = service.Return(returnLease);
        var rerentAfterReturnFailure = RequireLease(service.Rent<ReturnThrowingPooledItem>("pool.managed.return_hook_failure"));

        TestAssert.Equal(PoolCommandStatus.HookFailed, rentHookFailure.Status);
        TestAssert.True(rentHookFailure.Lease is null, "Rent hook failure must not expose an untracked lease.");
        TestAssert.Equal(1, RentThrowingPooledItem.DisposeCount);
        AssertSnapshot("pool.managed.rent_hook_failure", service, capacity: 0, totalCreated: 1, rentMisses: 1, totalRetired: 1, rentedCount: 0);
        TestAssert.True(service.TryGetSnapshot("pool.managed.rent_hook_failure", out var rentFailureSnapshot), "Rent hook failure pool should expose a stable snapshot.");
        TestAssert.Equal(0, rentFailureSnapshot.AvailableCount);
        TestAssert.Equal(0, rentFailureSnapshot.OwnerCount);

        TestAssert.Equal(PoolCommandStatus.HookFailed, returned.Status);
        TestAssert.True(returnLease.Instance.Disposed, "Return hook failure should retire and dispose the failed item.");
        TestAssert.True(!ReferenceEquals(returnLease.Instance, rerentAfterReturnFailure.Instance), "Return hook failure should prevent reuse of the failed item.");
        AssertSnapshot("pool.managed.return_hook_failure", service, capacity: 1, totalCreated: 2, rentMisses: 1, totalRetired: 1, rentedCount: 1);
        TestAssert.True(service.TryGetSnapshot("pool.managed.return_hook_failure", out var returnFailureSnapshot), "Return hook failure pool should expose a stable snapshot.");
        TestAssert.Equal(0, returnFailureSnapshot.AvailableCount);
        TestAssert.Equal(0, returnFailureSnapshot.OwnerCount);
    }

    public static void OverflowPoliciesAreDeterministic()
    {
        var service = new ObjectPoolService();
        _ = service.RegisterPool(CreateDescriptor("pool.managed.fail_fast", typeof(TrackedPooledItem), initialCapacity: 1, maxCapacity: 1, overflowPolicy: PoolOverflowPolicy.FailFast));
        _ = service.RegisterPool(CreateDescriptor("pool.managed.expand", typeof(TrackedPooledItem), initialCapacity: 1, maxCapacity: 2, overflowPolicy: PoolOverflowPolicy.ExpandUntilMax));
        _ = service.RegisterPool(CreateDescriptor("pool.managed.transient", typeof(TrackedPooledItem), initialCapacity: 1, maxCapacity: 1, overflowPolicy: PoolOverflowPolicy.RentTransientUnpooled));
        _ = service.PrewarmAsync("pool.managed.fail_fast", 1).GetAwaiter().GetResult();
        _ = service.PrewarmAsync("pool.managed.expand", 1).GetAwaiter().GetResult();
        _ = service.PrewarmAsync("pool.managed.transient", 1).GetAwaiter().GetResult();

        var failFirst = service.Rent<TrackedPooledItem>("pool.managed.fail_fast");
        var failSecond = service.Rent<TrackedPooledItem>("pool.managed.fail_fast");
        var expandFirst = service.Rent<TrackedPooledItem>("pool.managed.expand");
        var expandSecond = service.Rent<TrackedPooledItem>("pool.managed.expand");
        var expandThird = service.Rent<TrackedPooledItem>("pool.managed.expand");
        var transientFirst = service.Rent<TrackedPooledItem>("pool.managed.transient");
        var transientSecond = service.Rent<TrackedPooledItem>("pool.managed.transient");
        var transientLease = RequireLease(transientSecond);
        var transientReturn = service.Return(transientLease);

        TestAssert.Equal(PoolCommandStatus.Rented, failFirst.Status);
        TestAssert.Equal(PoolCommandStatus.CapacityExhausted, failSecond.Status);
        TestAssert.Equal(PoolCommandStatus.Rented, expandFirst.Status);
        TestAssert.Equal(PoolCommandStatus.Rented, expandSecond.Status);
        TestAssert.Equal(PoolCommandStatus.CapacityExhausted, expandThird.Status);
        TestAssert.Equal(PoolCommandStatus.Rented, transientFirst.Status);
        TestAssert.Equal(PoolCommandStatus.Rented, transientSecond.Status);
        TestAssert.True(transientLease.IsTransientUnpooled, "Transient overflow rent should mark its lease.");
        TestAssert.Equal(PoolCommandStatus.Returned, transientReturn.Status);

        AssertSnapshot("pool.managed.fail_fast", service, capacity: 1, totalCreated: 1, rentMisses: 1, totalRetired: 0, rentedCount: 1);
        AssertSnapshot("pool.managed.expand", service, capacity: 2, totalCreated: 2, rentMisses: 2, totalRetired: 0, rentedCount: 2);
        AssertSnapshot("pool.managed.transient", service, capacity: 1, totalCreated: 2, rentMisses: 1, totalRetired: 1, rentedCount: 1);
    }

    public static void TrimDisposeAndLateReturnsLeaveStableSnapshots()
    {
        var service = new ObjectPoolService();
        _ = service.RegisterPool(CreateDescriptor("pool.managed.trim", typeof(TrackedPooledItem), initialCapacity: 3, maxCapacity: 3));
        _ = service.PrewarmAsync("pool.managed.trim", 3).GetAwaiter().GetResult();
        var rented = RequireLease(service.Rent<TrackedPooledItem>("pool.managed.trim", new PoolRentOptions("procedure.boot")));

        var trim = service.Trim("pool.managed.trim", new PoolTrimOptions(targetAvailableCount: 1));
        var dispose = service.DisposePool("pool.managed.trim");
        var disposeAgain = service.DisposePool("pool.managed.trim");
        var rentAfterDispose = service.Rent<TrackedPooledItem>("pool.managed.trim");
        var lateReturn = service.Return(rented, new PoolReturnOptions(PoolReturnReason.PoolDisposed));

        TestAssert.Equal(PoolCommandStatus.Trimmed, trim.Status);
        TestAssert.Equal(1, trim.AffectedCount);
        TestAssert.True(service.TryGetSnapshot("pool.managed.trim", out var disposedSnapshot), "Disposed pool should keep a stable snapshot.");
        TestAssert.Equal(PoolCommandStatus.Disposed, dispose.Status);
        TestAssert.Equal(2, dispose.AffectedCount);
        TestAssert.Equal(PoolCommandStatus.NoOp, disposeAgain.Status);
        TestAssert.Equal(PoolCommandStatus.Disposed, rentAfterDispose.Status);
        TestAssert.Equal(PoolCommandStatus.Disposed, lateReturn.Status);
        TestAssert.Equal(PoolState.Disposed, disposedSnapshot.State);
        TestAssert.Equal(0, disposedSnapshot.AvailableCount);
        TestAssert.Equal(0, disposedSnapshot.RentedCount);
        TestAssert.Equal(0, disposedSnapshot.Capacity);
        TestAssert.Equal(3, disposedSnapshot.MaxCapacity);
        TestAssert.Equal(1, disposedSnapshot.TotalRetired);
    }

    public static void ManagedPoolReadyPathsStayPureCoreAndRegistryFree()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var fileName in new[]
        {
            "ObjectPoolService.cs",
            "IPooledObject.cs",
            "PoolRentContext.cs",
            "PoolReturnContext.cs"
        })
        {
            var source = File.ReadAllText(Path.Combine(runtimeRoot, fileName));
            foreach (var token in ForbiddenHotPathTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{fileName} should keep managed pool hot paths free of {token}.");
            }
        }
    }

    private static ObjectPoolDescriptor CreateDescriptor(
        string poolId,
        Type itemType,
        int initialCapacity,
        int maxCapacity,
        PoolOverflowPolicy overflowPolicy = PoolOverflowPolicy.ExpandUntilMax,
        PoolResetPolicy resetPolicy = PoolResetPolicy.TryResetOnReturn)
    {
        return new ObjectPoolDescriptor(
            poolId,
            PoolObjectKind.ManagedObject,
            itemType,
            resourceKey: null,
            initialCapacity,
            maxCapacity,
            overflowPolicy,
            resetPolicy,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core);
    }

    private static PoolLease<T> RequireLease<T>(PoolRentResult<T> result) where T : class
    {
        TestAssert.Equal(PoolCommandStatus.Rented, result.Status);
        TestAssert.True(result.Lease is not null, "Successful rent should expose a lease.");
        return result.Lease!;
    }

    private static void AssertSnapshot(
        string poolId,
        ObjectPoolService service,
        int capacity,
        long totalCreated,
        long rentMisses,
        long totalRetired,
        int rentedCount)
    {
        TestAssert.True(service.TryGetSnapshot(poolId, out var snapshot), $"{poolId} should expose a snapshot.");
        TestAssert.Equal(capacity, snapshot.Capacity);
        TestAssert.Equal(totalCreated, snapshot.TotalCreated);
        TestAssert.Equal(rentMisses, snapshot.RentMisses);
        TestAssert.Equal(totalRetired, snapshot.TotalRetired);
        TestAssert.Equal(rentedCount, snapshot.RentedCount);
    }

    public sealed class TrackedPooledItem : IPooledObject, IDisposable
    {
        public int RentCount { get; private set; }

        public int ReturnResetCount { get; private set; }

        public bool FailNextReset { get; set; }

        public bool Disposed { get; private set; }

        public void OnRent(PoolRentContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            RentCount++;
        }

        public bool TryResetOnReturn(PoolReturnContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            ReturnResetCount++;
            if (!FailNextReset)
            {
                return true;
            }

            FailNextReset = false;
            return false;
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }

    public sealed class PlainPooledItem
    {
    }

    public sealed class RentThrowingPooledItem : IPooledObject, IDisposable
    {
        public static int DisposeCount { get; private set; }

        public static void ResetCounters()
        {
            DisposeCount = 0;
        }

        public void OnRent(PoolRentContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            throw new InvalidOperationException("Test rent hook failure.");
        }

        public bool TryResetOnReturn(PoolReturnContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            return true;
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    public sealed class ReturnThrowingPooledItem : IPooledObject, IDisposable
    {
        public bool Disposed { get; private set; }

        public void OnRent(PoolRentContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
        }

        public bool TryResetOnReturn(PoolReturnContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            throw new InvalidOperationException("Test return hook failure.");
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }

    public sealed class NoPublicConstructorItem
    {
        private NoPublicConstructorItem()
        {
        }
    }
}
