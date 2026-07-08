using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ConfigServiceTests
{
    public static void ConfigServiceContractExposesApprovedCoreSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IConfigService)), "IConfigService should be lifecycle-compatible.");
        RequireProperty(typeof(IConfigService), nameof(IConfigService.IsLoaded), typeof(bool));
        RequireProperty(typeof(IConfigService), nameof(IConfigService.SnapshotInfo), typeof(ConfigSnapshotInfo));

        RequireMethod(typeof(IConfigService), nameof(IConfigService.GetTable), typeof(object), returnsGenericArgument: true);
        RequireMethod(typeof(IConfigService), nameof(IConfigService.TryGetTable), typeof(bool), returnsGenericArgument: false, typeof(object).MakeByRefType());
        RequireMethod(typeof(IConfigService), nameof(IConfigService.GetRow), typeof(object), returnsGenericArgument: true, typeof(string), typeof(string));
        RequireMethod(typeof(IConfigService), nameof(IConfigService.TryGetRow), typeof(bool), returnsGenericArgument: false, typeof(string), typeof(string), typeof(object).MakeByRefType());
        RequireMethod(typeof(IConfigService), nameof(IConfigService.ReloadAsync), typeof(Task<ConfigReloadResult>), typeof(CancellationToken));
        RequireMethod(typeof(IConfigService), nameof(IConfigService.Validate), typeof(ConfigValidationReport));

        foreach (var memberType in PublicApiTypes(typeof(IConfigService)))
        {
            TestAssert.True(
                !ContainsAny(
                    memberType.FullName ?? memberType.Name,
                    "cfg.",
                    "Luban",
                    "ByteBuf",
                    "Json",
                    "Excel",
                    "FileAccess",
                    "ResourceLoader"),
                $"IConfigService should not expose generated, tooling, JSON, workbook, or file-loader type {memberType.FullName}.");
        }
    }

    public static void ConfigSnapshotAndValidationModelsRemainPlainValues()
    {
        var descriptor = new ConfigTableDescriptor(
            "projectdefault_startupconfig",
            "cfg.ProjectDefault.StartupConfig",
            rowCount: 1,
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false);
        var snapshot = new ConfigSnapshotInfo(
            "sprint-4",
            "build.local",
            DateTimeOffset.UnixEpoch,
            [descriptor]);
        var warning = new ConfigValidationIssue(
            ConfigValidationSeverity.Warning,
            "gf.config.startup_config_missing",
            "Startup config is missing.",
            "projectdefault_startupconfig",
            rowKey: null,
            new Dictionary<string, string>
            {
                ["expected_table"] = "projectdefault_startupconfig"
            });
        var report = new ConfigValidationReport([warning]);
        var load = ConfigLoadResult.Success(snapshot, report);
        var reload = ConfigReloadResult.Success(snapshot);
        var error = new ConfigValidationIssue(
            ConfigValidationSeverity.Error,
            "gf.config.required_table_missing",
            "Required table is missing.");
        var failedLoad = ConfigLoadResult.Failure(ConfigValidationReport.Failure(error));
        var failedReload = ConfigReloadResult.Failure(ConfigValidationReport.Failure(error));

        RequireProperty(typeof(ConfigTableDescriptor), nameof(ConfigTableDescriptor.TableKey), typeof(string));
        RequireProperty(typeof(ConfigTableDescriptor), nameof(ConfigTableDescriptor.TableTypeName), typeof(string));
        RequireProperty(typeof(ConfigTableDescriptor), nameof(ConfigTableDescriptor.RowCount), typeof(int));
        RequireProperty(typeof(ConfigTableDescriptor), nameof(ConfigTableDescriptor.Category), typeof(FrameworkPackageCategory));
        RequireProperty(typeof(ConfigTableDescriptor), nameof(ConfigTableDescriptor.RequiredForCoreBoot), typeof(bool));
        RequireProperty(typeof(ConfigSnapshotInfo), nameof(ConfigSnapshotInfo.SchemaVersion), typeof(string));
        RequireProperty(typeof(ConfigSnapshotInfo), nameof(ConfigSnapshotInfo.BuildId), typeof(string));
        RequireProperty(typeof(ConfigSnapshotInfo), nameof(ConfigSnapshotInfo.LoadedAt), typeof(DateTimeOffset));
        RequireProperty(typeof(ConfigSnapshotInfo), nameof(ConfigSnapshotInfo.TableDescriptors), typeof(IReadOnlyList<ConfigTableDescriptor>));
        RequireProperty(typeof(ConfigSnapshotInfo), nameof(ConfigSnapshotInfo.TableRowCounts), typeof(IReadOnlyDictionary<string, int>));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.SystemId), typeof(string));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.Code), typeof(string));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.Message), typeof(string));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.Severity), typeof(ConfigValidationSeverity));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.TableKey), typeof(string));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.RowKey), typeof(string));
        RequireProperty(typeof(ConfigValidationIssue), nameof(ConfigValidationIssue.Context), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(ConfigValidationReport), nameof(ConfigValidationReport.Succeeded), typeof(bool));
        RequireProperty(typeof(ConfigValidationReport), nameof(ConfigValidationReport.Issues), typeof(IReadOnlyList<ConfigValidationIssue>));
        RequireProperty(typeof(ConfigLoadResult), nameof(ConfigLoadResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ConfigLoadResult), nameof(ConfigLoadResult.SnapshotInfo), typeof(ConfigSnapshotInfo));
        RequireProperty(typeof(ConfigLoadResult), nameof(ConfigLoadResult.Report), typeof(ConfigValidationReport));
        RequireProperty(typeof(ConfigReloadResult), nameof(ConfigReloadResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ConfigReloadResult), nameof(ConfigReloadResult.SnapshotInfo), typeof(ConfigSnapshotInfo));
        RequireProperty(typeof(ConfigReloadResult), nameof(ConfigReloadResult.Report), typeof(ConfigValidationReport));

        TestAssert.Equal("GF-CONFIG", warning.SystemId);
        TestAssert.Equal(1, snapshot.TableRowCounts["projectdefault_startupconfig"]);
        TestAssert.True(report.Succeeded, "Warning-only validation report should remain successful.");
        TestAssert.True(load.Succeeded, "Load result should preserve success state.");
        TestAssert.True(reload.Succeeded, "Reload result should preserve success state.");
        TestAssert.True(!failedLoad.Succeeded, "Failed load result should preserve failure state.");
        TestAssert.True(!failedReload.Succeeded, "Failed reload result should preserve failure state.");
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new ConfigTableDescriptor("table", "Table", -1, FrameworkPackageCategory.Core, true));
        TestAssert.Throws<ArgumentException>(() => new ConfigSnapshotInfo("schema", "build", DateTimeOffset.UnixEpoch, [descriptor, descriptor]));
        TestAssert.Throws<ArgumentException>(() => ConfigLoadResult.Success(snapshot, ConfigValidationReport.Failure(error)));
        TestAssert.Throws<ArgumentException>(() => ConfigReloadResult.Success(snapshot, ConfigValidationReport.Failure(error)));
        TestAssert.Throws<ArgumentException>(() => ConfigLoadResult.Failure(ConfigValidationReport.Success()));
        TestAssert.Throws<ArgumentException>(() => ConfigLoadResult.Failure(report));
        TestAssert.Throws<ArgumentException>(() => new ConfigLoadResult(succeeded: false, snapshot, ConfigValidationReport.Failure(error)));
        TestAssert.Throws<ArgumentException>(() => ConfigReloadResult.Failure(ConfigValidationReport.Success()));
        TestAssert.Throws<ArgumentException>(() => ConfigReloadResult.Failure(report));
        TestAssert.Throws<ArgumentException>(() => new ConfigReloadResult(succeeded: false, snapshot, ConfigValidationReport.Failure(error)));

        foreach (var type in ConfigPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void ConfigTableAccessSemanticsAreExplicitBeforeLoadAndForMissingTables()
    {
        var unloaded = ContractConfigService.Unloaded();

        TestAssert.True(!unloaded.IsLoaded, "Contract test service should start unloaded.");
        TestAssert.Equal(ConfigSnapshotInfo.Empty, unloaded.SnapshotInfo);
        TestAssert.Throws<InvalidOperationException>(() => unloaded.GetTable<SampleTable>());
        TestAssert.True(!unloaded.TryGetTable<SampleTable>(out _), "TryGetTable should return false before load.");
        TestAssert.Throws<InvalidOperationException>(() => unloaded.GetRow<SampleRow>("sample.table", "row-1"));
        TestAssert.True(!unloaded.TryGetRow<SampleRow>("sample.table", "row-1", out _), "TryGetRow should return false before load.");

        var row = new SampleRow("row-1");
        var loaded = ContractConfigService.Loaded(
            new SampleTable(row),
            "sample.table",
            row.RowKey,
            row);

        TestAssert.True(loaded.IsLoaded, "Loaded contract service should report loaded state.");
        TestAssert.Equal(1, loaded.SnapshotInfo.TableRowCounts["sample.table"]);
        TestAssert.Equal(row, loaded.GetTable<SampleTable>().Rows.Single());
        TestAssert.True(loaded.TryGetTable<SampleTable>(out var resolvedTable), "TryGetTable should return loaded table.");
        TestAssert.Equal(row, resolvedTable.Rows.Single());
        TestAssert.True(!loaded.TryGetTable<MissingTable>(out _), "TryGetTable should return false for absent tables.");
        TestAssert.Throws<KeyNotFoundException>(() => loaded.GetTable<MissingTable>());
        TestAssert.Equal(row, loaded.GetRow<SampleRow>("sample.table", "row-1"));
        TestAssert.True(loaded.TryGetRow<SampleRow>("sample.table", "row-1", out var resolvedRow), "TryGetRow should return loaded row.");
        TestAssert.Equal(row, resolvedRow);
        TestAssert.True(!loaded.TryGetRow<SampleRow>("sample.table", "missing", out _), "TryGetRow should return false for missing rows.");
        TestAssert.Throws<KeyNotFoundException>(() => loaded.GetRow<SampleRow>("sample.table", "missing"));
    }

    public static void ConfigContractsAvoidRuntimeSourceAndBoundaryDrift()
    {
        foreach (var type in ConfigPublicTypes())
        {
            AssertPublicApiIsPlain(type);
            foreach (var memberType in PublicApiTypes(type))
            {
                var name = memberType.FullName ?? memberType.Name;
                TestAssert.True(
                    !ContainsAny(
                        name,
                        "cfg.",
                        "Luban",
                        "ByteBuf",
                        "Json",
                        "Excel",
                        "FileAccess",
                        "ResourceLoader",
                        "PackedScene",
                        "SceneTree",
                        "DefaultFlow",
                        "ProjectDefault"),
                    $"{type.Name} should stay contract-only and not expose runtime source or deferred system type {name}.");
            }
        }

        TestAssert.True(
            !typeof(IConfigService)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Any(method => method.Name is "LoadAsync" or "LoadGeneratedBytesAsync" or "LoadFromPathAsync"),
            "Story 001 should not expose active generated-byte loading APIs on IConfigService.");
    }

    private static Type[] ConfigPublicTypes()
    {
        return
        [
            typeof(IConfigService),
            typeof(ConfigTableDescriptor),
            typeof(ConfigSnapshotInfo),
            typeof(ConfigValidationSeverity),
            typeof(ConfigValidationIssue),
            typeof(ConfigValidationReport),
            typeof(ConfigLoadResult),
            typeof(ConfigReloadResult)
        ];
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        params Type[] parameterTypes)
    {
        return RequireMethod(owner, name, returnType, returnsGenericArgument: false, genericMethod: false, parameterTypes);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        bool returnsGenericArgument,
        params Type[] parameterTypes)
    {
        return RequireMethod(owner, name, returnType, returnsGenericArgument, genericMethod: true, parameterTypes);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        bool returnsGenericArgument,
        bool genericMethod,
        params Type[] parameterTypes)
    {
        var method = owner.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.IsGenericMethodDefinition == genericMethod &&
                HasMatchingParameters(candidate, parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        var effectiveReturnType = returnsGenericArgument
            ? method!.GetGenericArguments().Single()
            : returnType;
        TestAssert.Equal(effectiveReturnType, method!.ReturnType);
        return method;
    }

    private static bool HasMatchingParameters(MethodInfo method, Type[] parameterTypes)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != parameterTypes.Length)
        {
            return false;
        }

        for (var index = 0; index < parameters.Length; index++)
        {
            var expected = parameterTypes[index];
            var actual = parameters[index].ParameterType;
            if (method.IsGenericMethodDefinition && expected == typeof(object).MakeByRefType())
            {
                var genericArgument = method.GetGenericArguments().Single().MakeByRefType();
                if (actual == genericArgument)
                {
                    continue;
                }
            }

            if (actual != expected)
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertPublicApiIsPlain(Type payloadType)
    {
        foreach (var memberType in PublicApiTypes(payloadType))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(memberType),
                $"{payloadType.Name} should not expose forbidden runtime object type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicApiTypes(Type owner)
    {
        return owner
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .SelectMany(PublicMemberReferencedTypes);
    }

    private static IEnumerable<Type> PublicMemberReferencedTypes(MemberInfo member)
    {
        switch (member)
        {
            case PropertyInfo property:
                yield return property.PropertyType;
                break;
            case FieldInfo field:
                yield return field.FieldType;
                break;
            case MethodInfo method when !method.IsSpecialName:
                yield return method.ReturnType;
                foreach (var parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
            case ConstructorInfo constructor:
                foreach (var parameter in constructor.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        if (type.IsByRef)
        {
            type = type.GetElementType()!;
        }

        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType.IsGenericType)
        {
            return effectiveType.GetGenericArguments().Any(IsForbiddenPayloadType);
        }

        if (effectiveType.IsGenericParameter)
        {
            return false;
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(effectiveType) ||
            ContainsAny(
                effectiveType.FullName ?? effectiveType.Name,
                "PackedScene",
                "SceneTree",
                "Variant",
                "FairyGUI",
                "SoundManager",
                "PlatformSdk");
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private sealed record SampleRow(string RowKey);

    private sealed record SampleTable(IReadOnlyList<SampleRow> Rows)
    {
        public SampleTable(SampleRow row)
            : this([row])
        {
        }
    }

    private sealed record MissingTable;

    private sealed class ContractConfigService : IConfigService
    {
        private readonly Dictionary<Type, object> _tables;
        private readonly Dictionary<(string TableKey, string RowKey), object> _rows;

        private ContractConfigService(
            ConfigSnapshotInfo snapshotInfo,
            Dictionary<Type, object> tables,
            Dictionary<(string TableKey, string RowKey), object> rows)
        {
            SnapshotInfo = snapshotInfo;
            _tables = tables;
            _rows = rows;
        }

        public string ServiceName => "GF-CONFIG";

        public IReadOnlyList<Type> RequiredServices => Array.Empty<Type>();

        public IReadOnlyList<Type> OptionalServices => Array.Empty<Type>();

        public bool IsLoaded => !ReferenceEquals(SnapshotInfo, ConfigSnapshotInfo.Empty);

        public ConfigSnapshotInfo SnapshotInfo { get; }

        public static ContractConfigService Unloaded()
        {
            return new ContractConfigService(ConfigSnapshotInfo.Empty, [], []);
        }

        public static ContractConfigService Loaded<TTable, TRow>(
            TTable table,
            string tableKey,
            string rowKey,
            TRow row)
            where TTable : class
            where TRow : class
        {
            return new ContractConfigService(
                new ConfigSnapshotInfo(
                    "unit-test",
                    "unit-test",
                    DateTimeOffset.UnixEpoch,
                    [new ConfigTableDescriptor(tableKey, typeof(TTable).FullName ?? typeof(TTable).Name, 1, FrameworkPackageCategory.Core, requiredForCoreBoot: true)]),
                new Dictionary<Type, object>
                {
                    [typeof(TTable)] = table
                },
                new Dictionary<(string TableKey, string RowKey), object>
                {
                    [(tableKey, rowKey)] = row
                });
        }

        public TTable GetTable<TTable>()
            where TTable : class
        {
            EnsureLoaded();
            if (TryGetTable<TTable>(out var table))
            {
                return table;
            }

            throw new KeyNotFoundException($"Config table is not loaded: {typeof(TTable).FullName}");
        }

        public bool TryGetTable<TTable>(out TTable table)
            where TTable : class
        {
            if (!IsLoaded || !_tables.TryGetValue(typeof(TTable), out var value))
            {
                table = null!;
                return false;
            }

            table = (TTable)value;
            return true;
        }

        public TRow GetRow<TRow>(string tableKey, string rowKey)
            where TRow : class
        {
            EnsureLoaded();
            if (TryGetRow<TRow>(tableKey, rowKey, out var row))
            {
                return row;
            }

            throw new KeyNotFoundException($"Config row is not loaded: {tableKey}/{rowKey}");
        }

        public bool TryGetRow<TRow>(string tableKey, string rowKey, out TRow row)
            where TRow : class
        {
            if (!IsLoaded || !_rows.TryGetValue((tableKey, rowKey), out var value) || value is not TRow typedRow)
            {
                row = null!;
                return false;
            }

            row = typedRow;
            return true;
        }

        public Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ConfigReloadResult.Success(SnapshotInfo));
        }

        public ConfigValidationReport Validate()
        {
            return ConfigValidationReport.Success();
        }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        private void EnsureLoaded()
        {
            if (!IsLoaded)
            {
                throw new InvalidOperationException("Generated config snapshot is not loaded.");
            }
        }
    }
}
