using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class NetworkRequestServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "HTTPRequest",
        "WebSocketPeer",
        "StreamPeerTcp",
        "HttpClient",
        "System.Net.Sockets",
        "GeekServer",
        "Protobuf",
        "PlatformSdk",
        "GameFrameworkAtGodot.ProjectDefault"
    ];

    public static void NetworkRequestContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(INetworkRequestService)), "INetworkRequestService should be lifecycle-compatible.");
        RequireProperty(typeof(INetworkRequestService), nameof(INetworkRequestService.FallbackStatus), typeof(NetworkRequestFallbackStatus));
        RequireMethod(
            typeof(INetworkRequestService),
            nameof(INetworkRequestService.SendAsync),
            typeof(Task<NetworkResponse>),
            typeof(NetworkRequest),
            typeof(CancellationToken));

        RequireProperty(typeof(NetworkEndpointId), nameof(NetworkEndpointId.Value), typeof(string));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.EndpointId), typeof(string));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.Method), typeof(string));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.RelativePath), typeof(string));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.Headers), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.BodyMetadata), typeof(NetworkRequestBodyMetadata));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.Timeout), typeof(TimeSpan));
        RequireProperty(typeof(NetworkRequest), nameof(NetworkRequest.EnvironmentId), typeof(string));
        RequireProperty(typeof(NetworkRequestBodyMetadata), nameof(NetworkRequestBodyMetadata.SizeBytes), typeof(long));
        RequireProperty(typeof(NetworkRequestBodyMetadata), nameof(NetworkRequestBodyMetadata.ContentType), typeof(string));
        RequireProperty(typeof(NetworkRelativePath), nameof(NetworkRelativePath.Value), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.Succeeded), typeof(bool));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.Status), typeof(NetworkRequestStatus));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.EndpointId), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.EnvironmentId), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.Method), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.RelativePath), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.StatusCode), typeof(int));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.TransportStatus), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.BytesSent), typeof(long));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.BytesReceived), typeof(long));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.RetryCount), typeof(int));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.ErrorCode), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.Message), typeof(string));
        RequireProperty(typeof(NetworkResponse), nameof(NetworkResponse.Elapsed), typeof(TimeSpan));

        TestAssert.Equal("endpoint.dev.local", new NetworkEndpointId(" endpoint.dev.local ").Value);
        TestAssert.True(!NetworkEndpointId.TryNormalize("https://example.test/api", out _), "Raw URLs must not be valid endpoint ids.");
        TestAssert.True(!NetworkEndpointId.TryNormalize("Endpoint.Dev.Local", out _), "Endpoint ids must be lowercase stable keys.");
        TestAssert.True(!NetworkEndpointId.TryNormalize("endpoint.dev.local/path", out _), "Endpoint ids must not carry paths.");
        TestAssert.True(NetworkRequestMethod.TryNormalize(" get ", out var method), "Supported methods should normalize.");
        TestAssert.Equal(NetworkRequestMethod.Get, method);
        TestAssert.True(!NetworkRequestMethod.TryNormalize("TRACE", out _), "Unsupported methods should be rejected.");
        TestAssert.Equal("/version/manifest", new NetworkRelativePath("version/manifest").Value);
        TestAssert.True(!NetworkRelativePath.TryNormalize("https://example.test/version", out _), "Relative paths must not be full URLs.");
        TestAssert.True(!NetworkRelativePath.TryNormalize("/Users/chengyibo/token.txt", out _), "Relative paths must reject local absolute paths.");
        TestAssert.Equal("application/json", new NetworkRequestBodyMetadata(12, " application/json ").ContentType);

        foreach (var type in NetworkRequestPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void NetworkRequestResultsRejectInvalidInvariantsAndSanitize()
    {
        RequireNoPublicSetter(typeof(NetworkRequest), nameof(NetworkRequest.EndpointId));
        RequireNoPublicSetter(typeof(NetworkRequest), nameof(NetworkRequest.Method));
        RequireNoPublicSetter(typeof(NetworkRequest), nameof(NetworkRequest.RelativePath));
        RequireNoPublicSetter(typeof(NetworkRequest), nameof(NetworkRequest.Headers));
        RequireNoPublicSetter(typeof(NetworkRequestBodyMetadata), nameof(NetworkRequestBodyMetadata.SizeBytes));
        RequireNoPublicSetter(typeof(NetworkResponse), nameof(NetworkResponse.Status));
        RequireNoPublicSetter(typeof(NetworkResponse), nameof(NetworkResponse.EndpointId));

        var request = new NetworkRequest(
            " endpoint.dev.local ",
            "get",
            "version/manifest",
            new Dictionary<string, string>
            {
                ["Authorization"] = "Bearer should-not-leak",
                ["Cookie"] = "session=should-not-leak"
            },
            new NetworkRequestBodyMetadata(128, "application/json"),
            TimeSpan.FromSeconds(5),
            "local");
        var offline = NetworkResponse.OfflineUnavailable(request, request.EnvironmentId, TimeSpan.FromMilliseconds(3));
        var success = new NetworkResponse(
            NetworkRequestStatus.Succeeded,
            "endpoint.dev.local",
            "local",
            "GET",
            "/version/manifest",
            statusCode: 204,
            transportStatus: "ok",
            bytesSent: 0,
            bytesReceived: 2,
            retryCount: 0,
            errorCode: null,
            "Request completed.",
            TimeSpan.FromMilliseconds(2));
        var invalidEndpoint = NetworkResponse.InvalidEndpoint(
            new NetworkRequest("https://example.test/token", "GET", "version/manifest"),
            TimeSpan.Zero);
        var invalidPath = NetworkResponse.InvalidRelativePath(
            new NetworkRequest("endpoint.dev.local", "GET", "/Users/chengyibo/token.txt"),
            TimeSpan.Zero);

        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable, offline.Status);
        TestAssert.Equal("endpoint.dev.local", offline.EndpointId);
        TestAssert.Equal("local", offline.EnvironmentId);
        TestAssert.Equal(NetworkRequestMethod.Get, offline.Method);
        TestAssert.Equal("/version/manifest", offline.RelativePath);
        TestAssert.Equal("offline_fallback", offline.TransportStatus);
        TestAssert.Equal(0L, offline.BytesSent);
        TestAssert.Equal(0L, offline.BytesReceived);
        TestAssert.Equal(0, offline.RetryCount);
        TestAssert.Equal("gf.network.request.adapter.unavailable", offline.ErrorCode);
        TestAssert.True(!offline.Succeeded, "Offline fallback must not claim success.");
        TestAssert.True(success.Succeeded, "Successful response should report success.");
        TestAssert.Equal("[redacted]", invalidEndpoint.EndpointId);
        TestAssert.Equal("[redacted]", invalidPath.RelativePath);

        TestAssert.Throws<ArgumentException>(() => new NetworkEndpointId("https://example.test/api"));
        TestAssert.Throws<ArgumentException>(() => new NetworkRelativePath("/Users/chengyibo/token.txt"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new NetworkRequestBodyMetadata(-1));
        TestAssert.Throws<ArgumentException>(() => new NetworkRequestBodyMetadata(1, "https://example.test/body"));
        TestAssert.Throws<ArgumentException>(() => new NetworkResponse(
            NetworkRequestStatus.Succeeded,
            "endpoint.dev.local",
            "local",
            "GET",
            "version/manifest",
            statusCode: null,
            transportStatus: "ok",
            bytesSent: 0,
            bytesReceived: 0,
            retryCount: 0,
            errorCode: null,
            "Invalid success.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new NetworkResponse(
            NetworkRequestStatus.OfflineUnavailable,
            "endpoint.dev.local",
            "local",
            "GET",
            "version/manifest",
            statusCode: null,
            transportStatus: "offline_fallback",
            bytesSent: 0,
            bytesReceived: 0,
            retryCount: 0,
            errorCode: null,
            "Missing error code.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new NetworkResponse(
            NetworkRequestStatus.OfflineUnavailable,
            "endpoint.dev.local",
            "local",
            "GET",
            "version/manifest",
            statusCode: null,
            transportStatus: "offline_fallback",
            bytesSent: -1,
            bytesReceived: 0,
            retryCount: 0,
            "gf.network.invalid",
            "Invalid byte count.",
            TimeSpan.Zero));
    }

    public static void FallbackNetworkRequestServiceReturnsOfflineDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackNetworkRequestService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<INetworkRequestService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var request = new NetworkRequest(
            "endpoint.dev.local",
            "GET",
            "version/manifest",
            new Dictionary<string, string>
            {
                ["Authorization"] = "Bearer should-not-leak",
                ["Cookie"] = "session=should-not-leak"
            },
            new NetworkRequestBodyMetadata(42, "application/json"),
            TimeSpan.FromSeconds(1),
            "local");
        var offline = service.SendAsync(request, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var cancelledToken = new CancellationToken(canceled: true);
        var cancelled = service.SendAsync(request, cancelledToken)
            .GetAwaiter()
            .GetResult();
        var invalidEndpoint = service.SendAsync(
                new NetworkRequest("https://example.test/token", "GET", "version/manifest"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidMethod = service.SendAsync(
                new NetworkRequest("endpoint.dev.local", "TRACE", "version/manifest"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidPath = service.SendAsync(
                new NetworkRequest("endpoint.dev.local", "GET", "/Users/chengyibo/token.txt"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(NetworkRequestFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable, offline.Status);
        TestAssert.Equal(NetworkRequestStatus.Cancelled, cancelled.Status);
        TestAssert.Equal(NetworkRequestStatus.InvalidEndpointId, invalidEndpoint.Status);
        TestAssert.Equal(NetworkRequestStatus.InvalidMethod, invalidMethod.Status);
        TestAssert.Equal(NetworkRequestStatus.InvalidRelativePath, invalidPath.Status);
        TestAssert.Equal(0L, offline.BytesSent);
        TestAssert.Equal(0L, offline.BytesReceived);
        TestAssert.Equal(0, offline.RetryCount);

        var offlineDiagnostic = AssertDiagnostic(
            diagnostics,
            "gf.network.request.adapter.unavailable",
            FrameworkDiagnosticSeverity.Warning,
            blocksBoot: false);
        AssertDiagnosticContextKeys(offlineDiagnostic);
        TestAssert.Equal("endpoint.dev.local", offlineDiagnostic.Context["endpoint_id"]);
        TestAssert.Equal("local", offlineDiagnostic.Context["environment_id"]);
        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable.ToString(), offlineDiagnostic.Context["status"]);
        TestAssert.Equal("offline_fallback", offlineDiagnostic.Context["transport_status"]);
        TestAssert.Equal("0", offlineDiagnostic.Context["bytes_sent"]);
        TestAssert.Equal("0", offlineDiagnostic.Context["bytes_received"]);
        TestAssert.Equal("0", offlineDiagnostic.Context["retry_count"]);
        TestAssert.Equal("gf.network.request.adapter.unavailable", offlineDiagnostic.Context["error_code"]);
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.request.cancelled", FrameworkDiagnosticSeverity.Info, blocksBoot: false));
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.request.endpoint.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false));
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.request.method.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false));
        AssertDiagnosticContextKeys(AssertDiagnostic(diagnostics, "gf.network.request.path.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.network.request.adapter.unavailable"));
        AssertNoDiagnosticSecret(diagnostics, "should-not-leak");
        AssertNoDiagnosticSecret(diagnostics, "https://example.test");
        AssertNoDiagnosticSecret(diagnostics, "/Users/chengyibo");
        AssertNoDiagnosticSecret(diagnostics, "version/manifest");
    }

    public static void NetworkRequestContractSourceAvoidsTransportLeakage()
    {
        foreach (var path in NetworkRequestContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden network boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> NetworkRequestPublicTypes()
    {
        yield return typeof(INetworkRequestService);
        yield return typeof(NetworkRequestFallbackStatus);
        yield return typeof(NetworkRequestStatus);
        yield return typeof(NetworkEndpointId);
        yield return typeof(NetworkRequestMethod);
        yield return typeof(NetworkRelativePath);
        yield return typeof(NetworkRequestBodyMetadata);
        yield return typeof(NetworkRequest);
        yield return typeof(NetworkResponse);
        yield return typeof(FallbackNetworkRequestService);
    }

    private static IEnumerable<string> NetworkRequestContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "INetworkRequestService.cs"),
            Path.Combine(runtime, "NetworkRequestFallbackStatus.cs"),
            Path.Combine(runtime, "NetworkRequestStatus.cs"),
            Path.Combine(runtime, "NetworkEndpointId.cs"),
            Path.Combine(runtime, "NetworkRequestMethod.cs"),
            Path.Combine(runtime, "NetworkRelativePath.cs"),
            Path.Combine(runtime, "NetworkRequestBodyMetadata.cs"),
            Path.Combine(runtime, "NetworkRequest.cs"),
            Path.Combine(runtime, "NetworkResponse.cs"),
            Path.Combine(runtime, "FallbackNetworkRequestService.cs")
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
        TestAssert.True(diagnostic.Actions.Count > 0, "Network fallback diagnostics should include actionable remediation.");
        return diagnostic;
    }

    private static void AssertDiagnosticContextKeys(FrameworkDiagnosticRecord diagnostic)
    {
        var expectedKeys = new[]
        {
            "bytes_received",
            "bytes_sent",
            "elapsed_ms",
            "endpoint_id",
            "environment_id",
            "error_code",
            "retry_count",
            "status",
            "transport_status"
        };
        var actualKeys = diagnostic.Context.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        TestAssert.Equal(string.Join(",", expectedKeys), string.Join(",", actualKeys));
    }

    private static int CountDiagnostics(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Count(record => record.Code == code);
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
            $"Network diagnostics should not leak {secret}.");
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
               fullName.Contains("WebSocket", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GeekServer", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Protobuf", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
