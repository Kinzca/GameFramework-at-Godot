using GameFrameworkAtGodot.Core;

internal static class NetworkResourcePatchHandoffTests
{
    public static void PatchHandoffMetadataIsCompleteSanitizedAndValidationPending()
    {
        var result = NetworkResourcePatchHandoffPolicy.Evaluate(
            SuccessfulDownloadResult(),
            AllowedEndpointPolicy(),
            CurrentVersion(),
            CompatibleManifest(),
            NetworkResourcePatchValidationState.Pending,
            sourceCategory: NetworkResourcePatchSourceCategory.PatchCatalog);

        TestAssert.Equal(NetworkResourcePatchHandoffStatus.ResourceValidationPending, result.Status);
        TestAssert.True(result.DownloadStaged, "A successful download result should expose staged candidate metadata.");
        TestAssert.True(result.HandoffEligible, "Compatible candidates should be eligible for GF-RESOURCE validation.");
        TestAssert.True(result.ResourceValidationPending, "Pending GF-RESOURCE validation should be visible at the handoff boundary.");
        TestAssert.True(!result.ResourceValidationFailed, "Pending validation is not a failed validation.");
        TestAssert.True(result.ActivationDeferred, "Patch activation must remain deferred to GF-RESOURCE.");
        TestAssert.True(!result.ActivatesResourcePatch, "GF-NETWORK must not activate patches.");
        TestAssert.Equal(NetworkEndpointPolicyStatus.Allowed, result.EndpointPolicyStatus);
        TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.ResourceCompatibilityStatus);
        TestAssert.True(result.IssueCodes.Contains(NetworkResourcePatchHandoffPolicy.ResourceValidationPendingIssueCode), "Pending validation diagnostic should be present.");
        TestAssert.True(result.IssueCodes.Contains(NetworkResourcePatchHandoffPolicy.ActivationDeferredIssueCode), "Activation deferred diagnostic should be present.");

        var candidate = result.Candidate!;
        TestAssert.Equal("endpoint.dev.local", candidate.EndpointId);
        TestAssert.Equal("patch.catalog.local", candidate.CandidateId);
        TestAssert.Equal("/patches/v1/catalog.bin", candidate.RemotePath);
        TestAssert.Equal("user://game_framework/downloads/projectdefault/patch_catalog.bin", candidate.StagingPath);
        TestAssert.Equal("sha256-abcdef", candidate.ExpectedHash);
        TestAssert.Equal(128L, candidate.ExpectedSizeBytes);
        TestAssert.Equal(128L, candidate.BytesDownloaded);
        TestAssert.Equal(NetworkResourcePatchSourceCategory.PatchCatalog, candidate.SourceCategory);
        TestAssert.Equal(VersionResourceManifestCompatibility.CurrentManifestFormatVersion, candidate.ManifestFormatVersionId);
        TestAssert.Equal("resources-20260707", candidate.ResourceManifestVersionId);
        TestAssert.Equal("resources-20260707", candidate.RuntimeResourceVersionId);
        TestAssert.True(candidate.StagedOnly, "Handoff candidate should remain staged-only.");
        TestAssert.True(!candidate.ActivatesResourcePatch, "Handoff candidate should not activate patches.");
        AssertDiagnosticsSafe(result);
    }

    public static void ResourceManifestCompatibilityBlocksEligibilityBeforeActivation()
    {
        var result = NetworkResourcePatchHandoffPolicy.Evaluate(
            SuccessfulDownloadResult(),
            AllowedEndpointPolicy(),
            CurrentVersion(),
            IncompatibleManifest(),
            NetworkResourcePatchValidationState.Pending);

        TestAssert.Equal(NetworkResourcePatchHandoffStatus.Ineligible, result.Status);
        TestAssert.True(result.DownloadStaged, "Incompatible manifests can still have staged metadata.");
        TestAssert.True(!result.HandoffEligible, "Incompatible resource metadata must not be eligible for GF-RESOURCE validation.");
        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.ResourceCompatibilityStatus);
        TestAssert.True(result.IssueCodes.Contains("gf.version.resource_manifest.platform_mismatch"), "Platform mismatch should block eligibility.");
        TestAssert.True(result.ActivationDeferred, "Activation stays deferred even for rejected candidates.");
        TestAssert.True(!result.ActivatesResourcePatch, "Rejected candidates must not activate patches.");
        AssertDiagnosticsSafe(result);
    }

    public static void OfflineFallbackDownloadRemainsStagedOnlyAndIneligible()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var download = root.GetService<IDownloadService>()
            .DownloadAsync(ValidRequest(), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var result = NetworkResourcePatchHandoffPolicy.Evaluate(
            download,
            AllowedEndpointPolicy(),
            CurrentVersion(),
            CompatibleManifest(),
            NetworkResourcePatchValidationState.Pending);

        TestAssert.Equal(DownloadStatus.OfflineUnavailable, download.Status);
        TestAssert.Equal(NetworkResourcePatchHandoffStatus.DownloadStaged, result.Status);
        TestAssert.True(result.DownloadStaged, "Offline fallback still exposes staged-only metadata for diagnostics.");
        TestAssert.True(!result.HandoffEligible, "Offline fallback must not be treated as an eligible downloaded file.");
        TestAssert.True(result.IssueCodes.Contains(NetworkResourcePatchHandoffPolicy.DownloadNotSucceededIssueCode), "Offline download should block handoff eligibility.");
        TestAssert.True(result.IssueCodes.Contains("gf.network.download.adapter.unavailable"), "Original fallback diagnostic code should be retained.");
        TestAssert.True(result.ActivationDeferred, "Offline fallback must keep activation deferred.");
        TestAssert.True(!result.ActivatesResourcePatch, "Offline fallback must not activate patches.");
    }

    public static void ResourceValidationFailureIsReportedWithoutRollbackOrActivation()
    {
        var result = NetworkResourcePatchHandoffPolicy.Evaluate(
            SuccessfulDownloadResult(),
            AllowedEndpointPolicy(),
            CurrentVersion(),
            CompatibleManifest(),
            NetworkResourcePatchValidationState.Failed,
            ["gf.resource.patch.validation.hash_mismatch"]);

        TestAssert.Equal(NetworkResourcePatchHandoffStatus.ResourceValidationFailed, result.Status);
        TestAssert.True(result.HandoffEligible, "The candidate was eligible for validation before GF-RESOURCE rejected it.");
        TestAssert.True(result.ResourceValidationFailed, "Validation failure should be explicit.");
        TestAssert.True(!result.ResourceValidationPending, "Failed validation is no longer pending.");
        TestAssert.True(result.IssueCodes.Contains("gf.resource.patch.validation.hash_mismatch"), "Resource validation failure code should be retained.");
        TestAssert.True(result.IssueCodes.Contains(NetworkResourcePatchHandoffPolicy.ActivationDeferredIssueCode), "Activation should remain deferred after validation failure.");
        TestAssert.True(result.Diagnostics.All(record => !record.BlocksBoot), "Patch validation failure should not block Core boot.");
        TestAssert.True(!result.ActivatesResourcePatch, "Validation failure must not activate patches.");
    }

    public static void HandoffPolicySourceAvoidsResourceActivationAndConcreteTransportApis()
    {
        var root = TestRepository.FindRepositoryRoot();
        var files = new[]
        {
            "NetworkResourcePatchHandoffPolicy.cs",
            "NetworkResourcePatchHandoffCandidate.cs",
            "NetworkResourcePatchHandoffResult.cs"
        };
        var source = string.Join(
            Environment.NewLine,
            files.Select(file => File.ReadAllText(Path.Combine(
                root,
                "src",
                "GameFramework.Runtime.Core",
                "Runtime",
                file))));

        foreach (var forbidden in new[]
        {
            "IResourceService",
            "ResourceService",
            "ActivatePatch",
            "DeactivatePatch",
            "Rollback",
            "MountPck",
            "ResourceLoader",
            "FileAccess",
            "DirAccess",
            "HttpClient",
            "ClientWebSocket",
            "TcpClient",
            "Socket"
        })
        {
            TestAssert.True(
                !source.Contains(forbidden, StringComparison.Ordinal),
                "GF-NETWORK handoff must not call resource activation, pack, file, or concrete transport APIs: " + forbidden);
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

    private static DownloadResult SuccessfulDownloadResult()
    {
        var request = ValidRequest();
        var staging = DownloadStagingPolicy.Validate(request.StagingPath);
        var candidate = new DownloadStagedCandidate(
            request.EndpointId,
            request.CandidateId,
            request.RemotePath,
            staging.NormalizedPath!,
            request.ExpectedHash,
            request.ExpectedSizeBytes);

        return new DownloadResult(
            DownloadStatus.Succeeded,
            request.EndpointId,
            request.CandidateId,
            request.RemotePath,
            staging.NormalizedPath!,
            staging.Category,
            request.ExpectedHash,
            request.ExpectedSizeBytes,
            bytesDownloaded: 128,
            retryCount: 0,
            errorCode: null,
            "Patch catalog candidate staged by test adapter.",
            TimeSpan.FromMilliseconds(12),
            candidate);
    }

    private static NetworkEndpointPolicyResult AllowedEndpointPolicy()
    {
        return new NetworkEndpointPolicyResult(
            NetworkEndpointPolicyStatus.Allowed,
            NetworkEndpointActivationKind.Download,
            "endpoint.dev.local",
            "qa",
            VersionCompatibilityStatus.Compatible);
    }

    private static FrameworkVersionInfo CurrentVersion()
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            "1.2.3-app",
            "build-20260707",
            "config-20260707",
            "resources-20260707",
            "qa",
            "qa",
            "macos",
            VersionBuildMode.Qa);
    }

    private static VersionResourceManifestInfo CompatibleManifest()
    {
        return new VersionResourceManifestInfo(
            VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
            "1.2.3-app",
            "resources-20260707",
            "build-20260707",
            "config-20260707",
            "qa",
            "macos",
            "1.2.0");
    }

    private static VersionResourceManifestInfo IncompatibleManifest()
    {
        return new VersionResourceManifestInfo(
            VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
            "1.2.3-app",
            "resources-20260707",
            "build-20260707",
            "config-20260707",
            "qa",
            "windows",
            "1.2.0");
    }

    private static void AssertDiagnosticsSafe(NetworkResourcePatchHandoffResult result)
    {
        foreach (var record in result.Diagnostics)
        {
            TestAssert.Equal("GF-NETWORK", record.SystemId);
            foreach (var value in record.Context.Values)
            {
                TestAssert.True(
                    !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("/Users/", StringComparison.Ordinal) &&
                    !value.Contains("token", StringComparison.OrdinalIgnoreCase),
                    "Handoff diagnostics should not expose raw URLs, local paths, or tokens.");
            }
        }
    }
}
