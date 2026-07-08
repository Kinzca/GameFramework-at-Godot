using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class DownloadServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "HTTPRequest",
        "WebSocketPeer",
        "StreamPeerTcp",
        "HttpClient",
        "System.Net.Sockets",
        "FileAccess",
        "DirAccess",
        "ResourceLoader",
        "LoadPack",
        "GeekServer",
        "Protobuf",
        "PlatformSdk",
        "GameFrameworkAtGodot.ProjectDefault"
    ];

    public static void DownloadContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IDownloadService)), "IDownloadService should be lifecycle-compatible.");
        RequireProperty(typeof(IDownloadService), nameof(IDownloadService.FallbackStatus), typeof(DownloadFallbackStatus));
        RequireMethod(
            typeof(IDownloadService),
            nameof(IDownloadService.DownloadAsync),
            typeof(Task<DownloadResult>),
            typeof(DownloadRequest),
            typeof(IProgress<DownloadProgressSnapshot>),
            typeof(CancellationToken));

        RequireProperty(typeof(DownloadCandidateId), nameof(DownloadCandidateId.Value), typeof(string));
        RequireProperty(typeof(DownloadRemotePath), nameof(DownloadRemotePath.Value), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.EndpointId), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.CandidateId), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.RemotePath), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.StagingPath), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.ExpectedHash), typeof(string));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.ExpectedSizeBytes), typeof(long));
        RequireProperty(typeof(DownloadRequest), nameof(DownloadRequest.Timeout), typeof(TimeSpan));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.Succeeded), typeof(bool));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.Status), typeof(DownloadStatus));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.EndpointId), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.CandidateId), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.RemotePath), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.StagingPath), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.StagingPathCategory), typeof(DownloadStagingPathCategory));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.ExpectedHash), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.ExpectedSizeBytes), typeof(long));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.BytesDownloaded), typeof(long));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.RetryCount), typeof(int));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.ErrorCode), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.Message), typeof(string));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(DownloadResult), nameof(DownloadResult.StagedCandidate), typeof(DownloadStagedCandidate));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.EndpointId), typeof(string));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.CandidateId), typeof(string));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.StagingPathCategory), typeof(DownloadStagingPathCategory));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.BytesDownloaded), typeof(long));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.ExpectedSizeBytes), typeof(long));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.RetryCount), typeof(int));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.Status), typeof(DownloadStatus));
        RequireProperty(typeof(DownloadProgressSnapshot), nameof(DownloadProgressSnapshot.ErrorCode), typeof(string));
        RequireProperty(typeof(DownloadStagedCandidate), nameof(DownloadStagedCandidate.StagedOnly), typeof(bool));
        RequireProperty(typeof(DownloadStagedCandidate), nameof(DownloadStagedCandidate.ActivatesResourcePatch), typeof(bool));

        TestAssert.Equal("patch.catalog.local", new DownloadCandidateId(" patch.catalog.local ").Value);
        TestAssert.True(!DownloadCandidateId.TryNormalize("https://cdn.example.test/patch.bin", out _), "Candidate ids must not be raw URLs.");
        TestAssert.True(!DownloadCandidateId.TryNormalize("Patch.Catalog.Local", out _), "Candidate ids must be lowercase stable ids.");
        TestAssert.Equal("/patches/v1/catalog.bin", new DownloadRemotePath("patches/v1/catalog.bin").Value);
        TestAssert.True(!DownloadRemotePath.TryNormalize("https://cdn.example.test/patch.bin", out _), "Remote candidate paths must be endpoint-local.");
        TestAssert.True(!DownloadRemotePath.TryNormalize("../patch.bin", out _), "Remote candidate paths must reject traversal.");

        foreach (var type in DownloadPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void DownloadResultsRejectInvalidInvariantsAndSanitize()
    {
        RequireNoPublicSetter(typeof(DownloadRequest), nameof(DownloadRequest.EndpointId));
        RequireNoPublicSetter(typeof(DownloadRequest), nameof(DownloadRequest.CandidateId));
        RequireNoPublicSetter(typeof(DownloadRequest), nameof(DownloadRequest.RemotePath));
        RequireNoPublicSetter(typeof(DownloadRequest), nameof(DownloadRequest.StagingPath));
        RequireNoPublicSetter(typeof(DownloadResult), nameof(DownloadResult.Status));
        RequireNoPublicSetter(typeof(DownloadResult), nameof(DownloadResult.EndpointId));

        var request = ValidRequest();
        var staging = DownloadStagingPolicy.Validate(request.StagingPath);
        var offline = DownloadResult.OfflineUnavailable(request, staging, TimeSpan.FromMilliseconds(3));
        var invalidEndpoint = DownloadResult.InvalidEndpoint(
            new DownloadRequest("https://cdn.example.test/token", "patch.catalog.local", "patches/v1/catalog.bin", request.StagingPath),
            staging,
            TimeSpan.Zero);
        var invalidRemote = DownloadResult.InvalidRemotePath(
            new DownloadRequest("endpoint.dev.local", "patch.catalog.local", "/Users/chengyibo/private.bin", request.StagingPath),
            staging,
            TimeSpan.Zero);
        var progress = DownloadProgressSnapshot.FromResult(offline);

        TestAssert.Equal(DownloadStatus.OfflineUnavailable, offline.Status);
        TestAssert.Equal("endpoint.dev.local", offline.EndpointId);
        TestAssert.Equal("patch.catalog.local", offline.CandidateId);
        TestAssert.Equal("/patches/v1/catalog.bin", offline.RemotePath);
        TestAssert.Equal(DownloadStagingPathCategory.UserGameFrameworkDownloads, offline.StagingPathCategory);
        TestAssert.Equal("sha256-abcdef", offline.ExpectedHash);
        TestAssert.Equal(128L, offline.ExpectedSizeBytes);
        TestAssert.Equal(0L, offline.BytesDownloaded);
        TestAssert.Equal(0, offline.RetryCount);
        TestAssert.Equal("gf.network.download.adapter.unavailable", offline.ErrorCode);
        TestAssert.True(!offline.Succeeded, "Offline fallback must not claim success.");
        TestAssert.True(offline.StagedCandidate is not null, "Valid offline requests should carry staged-only handoff metadata.");
        TestAssert.True(offline.StagedCandidate!.StagedOnly, "GF-NETWORK handoff metadata should stay staged-only.");
        TestAssert.True(!offline.StagedCandidate.ActivatesResourcePatch, "GF-NETWORK must not activate resource patches.");
        TestAssert.Equal("[redacted]", invalidEndpoint.EndpointId);
        TestAssert.Equal("[redacted]", invalidRemote.RemotePath);
        TestAssert.Equal(DownloadStatus.OfflineUnavailable, progress.Status);
        TestAssert.Equal(0L, progress.BytesDownloaded);
        TestAssert.Equal(128L, progress.ExpectedSizeBytes);

        TestAssert.Throws<ArgumentException>(() => new DownloadCandidateId("https://cdn.example.test/patch.bin"));
        TestAssert.Throws<ArgumentException>(() => new DownloadRemotePath("../patch.bin"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new DownloadRequest("endpoint.dev.local", "patch.catalog.local", "patches/v1/catalog.bin", request.StagingPath, expectedSizeBytes: -1));
        TestAssert.Throws<ArgumentException>(() => new DownloadRequest("endpoint.dev.local", "patch.catalog.local", "patches/v1/catalog.bin", request.StagingPath, expectedHash: "https://cdn.example.test/hash"));
        TestAssert.Throws<ArgumentException>(() => new DownloadStagedCandidate(
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            request.StagingPath,
            "/Users/chengyibo/private/hash",
            128));
        TestAssert.Throws<ArgumentException>(() => new DownloadResult(
            DownloadStatus.OfflineUnavailable,
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            request.StagingPath,
            DownloadStagingPathCategory.UserGameFrameworkDownloads,
            expectedHash: "https://cdn.example.test/hash",
            expectedSizeBytes: null,
            bytesDownloaded: 0,
            retryCount: 0,
            errorCode: "gf.network.download.adapter.unavailable",
            "Unsafe hash metadata.",
            TimeSpan.Zero,
            stagedCandidate: null));
        TestAssert.Throws<ArgumentException>(() => new DownloadResult(
            DownloadStatus.Succeeded,
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            request.StagingPath,
            DownloadStagingPathCategory.UserGameFrameworkDownloads,
            expectedHash: null,
            expectedSizeBytes: null,
            bytesDownloaded: 0,
            retryCount: 0,
            errorCode: null,
            "Invalid success.",
            TimeSpan.Zero,
            stagedCandidate: null));
        TestAssert.Throws<ArgumentException>(() => new DownloadResult(
            DownloadStatus.OfflineUnavailable,
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            request.StagingPath,
            DownloadStagingPathCategory.UserGameFrameworkDownloads,
            expectedHash: null,
            expectedSizeBytes: null,
            bytesDownloaded: 0,
            retryCount: 0,
            errorCode: null,
            "Missing error code.",
            TimeSpan.Zero,
            stagedCandidate: null));
    }

    public static void FallbackDownloadServiceReturnsOfflineDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackDownloadService();
        var progress = new List<DownloadProgressSnapshot>();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IDownloadService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var offline = service.DownloadAsync(ValidRequest(), new Progress<DownloadProgressSnapshot>(progress.Add), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidStaging = service.DownloadAsync(
                new DownloadRequest("endpoint.dev.local", "patch.catalog.local", "patches/v1/catalog.bin", "/Users/chengyibo/private/token.bin"),
                null,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var cancelled = service.DownloadAsync(ValidRequest(), null, new CancellationToken(canceled: true))
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(DownloadFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(DownloadStatus.OfflineUnavailable, offline.Status);
        TestAssert.Equal(DownloadStatus.InvalidStagingPath, invalidStaging.Status);
        TestAssert.Equal(DownloadStatus.Cancelled, cancelled.Status);
        TestAssert.True(progress.Count == 1, "Fallback should report a final progress snapshot.");
        TestAssert.Equal(DownloadStatus.OfflineUnavailable, progress[0].Status);

        var offlineDiagnostic = AssertDiagnostic(diagnostics, "gf.network.download.adapter.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnosticContextKeys(offlineDiagnostic);
        TestAssert.Equal("endpoint.dev.local", offlineDiagnostic.Context["endpoint_id"]);
        TestAssert.Equal("patch.catalog.local", offlineDiagnostic.Context["candidate_id"]);
        TestAssert.Equal(DownloadStagingPathCategory.UserGameFrameworkDownloads.ToString(), offlineDiagnostic.Context["staged_path_category"]);
        TestAssert.Equal("0", offlineDiagnostic.Context["bytes_downloaded"]);
        TestAssert.Equal("128", offlineDiagnostic.Context["expected_size_bytes"]);
        TestAssert.Equal("0", offlineDiagnostic.Context["retry_count"]);
        TestAssert.Equal("gf.network.download.adapter.unavailable", offlineDiagnostic.Context["error_code"]);
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.download.staging_path.absolute", FrameworkDiagnosticSeverity.Warning, blocksBoot: false));
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.download.cancelled", FrameworkDiagnosticSeverity.Info, blocksBoot: false));
        AssertNoDiagnosticSecret(diagnostics, "/Users/chengyibo");
        AssertNoDiagnosticSecret(diagnostics, "token");
        AssertNoDiagnosticSecret(diagnostics, "https://cdn.example.test");
    }

    public static void DownloadContractSourceAvoidsTransportAndActivationLeakage()
    {
        foreach (var path in DownloadContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden download boundary token {token}.");
            }
        }
    }

    private static DownloadRequest ValidRequest()
    {
        return new DownloadRequest(
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            "user://game_framework/downloads/projectdefault/patch_catalog.bin",
            "sha256-abcdef",
            128,
            TimeSpan.FromSeconds(5));
    }

    private static IEnumerable<Type> DownloadPublicTypes()
    {
        yield return typeof(IDownloadService);
        yield return typeof(DownloadFallbackStatus);
        yield return typeof(DownloadStatus);
        yield return typeof(DownloadCandidateId);
        yield return typeof(DownloadRemotePath);
        yield return typeof(DownloadStagingPathCategory);
        yield return typeof(DownloadStagingPolicyStatus);
        yield return typeof(DownloadStagingPolicyResult);
        yield return typeof(DownloadRequest);
        yield return typeof(DownloadStagedCandidate);
        yield return typeof(DownloadProgressSnapshot);
        yield return typeof(DownloadResult);
        yield return typeof(FallbackDownloadService);
    }

    private static IEnumerable<string> DownloadContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IDownloadService.cs"),
            Path.Combine(runtime, "DownloadFallbackStatus.cs"),
            Path.Combine(runtime, "DownloadStatus.cs"),
            Path.Combine(runtime, "DownloadCandidateId.cs"),
            Path.Combine(runtime, "DownloadRemotePath.cs"),
            Path.Combine(runtime, "DownloadStagingPathCategory.cs"),
            Path.Combine(runtime, "DownloadStagingPolicyStatus.cs"),
            Path.Combine(runtime, "DownloadStagingPolicyResult.cs"),
            Path.Combine(runtime, "DownloadStagingPolicy.cs"),
            Path.Combine(runtime, "DownloadExpectedHashMetadata.cs"),
            Path.Combine(runtime, "DownloadRequest.cs"),
            Path.Combine(runtime, "DownloadStagedCandidate.cs"),
            Path.Combine(runtime, "DownloadProgressSnapshot.cs"),
            Path.Combine(runtime, "DownloadResult.cs"),
            Path.Combine(runtime, "FallbackDownloadService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Download fallback diagnostics should include actionable remediation.");
        return diagnostic;
    }

    private static void AssertDiagnosticContextKeys(FrameworkDiagnosticRecord diagnostic)
    {
        var expectedKeys = new[]
        {
            "bytes_downloaded",
            "candidate_id",
            "elapsed_ms",
            "endpoint_id",
            "error_code",
            "expected_size_bytes",
            "retry_count",
            "staged_path_category",
            "status"
        };
        var actualKeys = diagnostic.Context.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        TestAssert.Equal(string.Join(",", expectedKeys), string.Join(",", actualKeys));
    }

    private static void AssertNoDiagnosticSecret(IDiagnosticsService diagnostics, string secret)
    {
        var combined = string.Join(
            "\n",
            diagnostics.Recent().Select(record =>
                record.Message + "\n" +
                string.Join("\n", record.Context.Select(pair => pair.Key + "=" + pair.Value))));
        TestAssert.True(
            !combined.Contains(secret, StringComparison.Ordinal),
            $"Download diagnostics should not leak {secret}.");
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
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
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
               fullName.Contains("HttpClient", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Socket", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("StreamPeer", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("WebSocket", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FileAccess", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("DirAccess", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("ResourceLoader", StringComparison.OrdinalIgnoreCase);
    }
}
