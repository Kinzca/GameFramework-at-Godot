using GameFrameworkAtGodot.Core;
using System.Text.Json;

internal static class VersionMetadataDiagnosticsTests
{
    public static void MissingBuildInfoSourceProducesStableDiagnostic()
    {
        var result = new VersionBuildInfoMetadataLoader()
            .LoadFromSourceAsync(new StubBuildInfoSource(VersionBuildInfoSourceReadResult.Missing(VersionBuildInfoSchema.DefaultResourcePath)))
            .GetAwaiter()
            .GetResult();

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.MissingFile,
            "gf.version.build_info.missing_file");
        TestAssert.Equal(VersionBuildInfoSchema.DefaultResourcePath, result.Diagnostics[0].Context["source_path"]);
    }

    public static void InvalidJsonProducesStableDiagnostic()
    {
        var result = new VersionBuildInfoMetadataLoader().LoadJson("{ not json");

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.InvalidJson,
            "gf.version.build_info.invalid_json");
    }

    public static void MissingMandatoryFieldProducesFieldDiagnostic()
    {
        var json = VersionBuildInfoMetadataTests.ValidJson()
            .Replace("  \"config_build_id\": \"config-20260706-b\",\n", "", StringComparison.Ordinal);
        var result = new VersionBuildInfoMetadataLoader().LoadJson(json);

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.MissingMandatoryField,
            "gf.version.build_info.missing_field");
        TestAssert.Equal(VersionBuildInfoSchema.ConfigBuildIdField, result.Diagnostics[0].Context["field_name"]);
    }

    public static void UnsupportedValuesProduceStableDiagnostic()
    {
        var result = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson(channel: "public-store"));

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.UnsupportedValue,
            "gf.version.build_info.unsupported_value");
        TestAssert.Equal(VersionBuildInfoSchema.ChannelField, result.Diagnostics[0].Context["field_name"]);
        TestAssert.Equal("public-store", result.Diagnostics[0].Context["actual_value"]);

        var environmentResult = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson(environment: "liveops"));
        AssertFailedDiagnostic(
            environmentResult,
            VersionBuildInfoLoadStatus.UnsupportedValue,
            "gf.version.build_info.unsupported_value");
        TestAssert.Equal(VersionBuildInfoSchema.EnvironmentField, environmentResult.Diagnostics[0].Context["field_name"]);

        var platformResult = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson(platform: "console-x"));
        AssertFailedDiagnostic(
            platformResult,
            VersionBuildInfoLoadStatus.UnsupportedValue,
            "gf.version.build_info.unsupported_value");
        TestAssert.Equal(VersionBuildInfoSchema.PlatformField, platformResult.Diagnostics[0].Context["field_name"]);

        var buildModeResult = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson(buildMode: "shipping"));
        AssertFailedDiagnostic(
            buildModeResult,
            VersionBuildInfoLoadStatus.UnsupportedValue,
            "gf.version.build_info.unsupported_value");
        TestAssert.Equal(VersionBuildInfoSchema.BuildModeField, buildModeResult.Diagnostics[0].Context["field_name"]);

        var internalBuildModeResult = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson(buildMode: "internal"));
        AssertFailedDiagnostic(
            internalBuildModeResult,
            VersionBuildInfoLoadStatus.UnsupportedValue,
            "gf.version.build_info.unsupported_value");
        TestAssert.Equal(VersionBuildInfoSchema.BuildModeField, internalBuildModeResult.Diagnostics[0].Context["field_name"]);
    }

    public static void UnsafeLocalPathsAreRejectedAndRedacted()
    {
        foreach (var unsafePath in new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/Desktop/signing/build-info.json",
            "/home/ci/project/signing/build-info.json",
            "/tmp/gameframework/build-info.json",
            "/var/folders/local/build-info.json",
            "/etc/gameframework/build-info.json"
        })
        {
            var json = VersionBuildInfoMetadataTests.ValidJson()
                .Replace(
                    "\"build_id\": \"build-20260706-a\"",
                    $"\"build_id\": {JsonSerializer.Serialize(unsafePath)}",
                    StringComparison.Ordinal);
            var result = new VersionBuildInfoMetadataLoader().LoadJson(json);

            AssertFailedDiagnostic(
                result,
                VersionBuildInfoLoadStatus.UnsafeValue,
                "gf.version.build_info.unsafe_value");
            TestAssert.Equal(VersionBuildInfoSchema.BuildIdField, result.Diagnostics[0].Context["field_name"]);
            TestAssert.Equal("[redacted]", result.Diagnostics[0].Context["actual_value"]);
            AssertDiagnosticDoesNotContain(result.Diagnostics[0], unsafePath);
        }
    }

    public static void SourcePathAndSourceFailureMessageAreSanitized()
    {
        const string UnsafeSourcePath = "/home/ci/.secrets/build-info.json";
        const string UnsafeMessage = "Source read failed while opening /Users/example/project/build-info.json.";
        var result = new VersionBuildInfoMetadataLoader()
            .LoadFromSourceAsync(
                new StubBuildInfoSource(VersionBuildInfoSourceReadResult.Failed(
                    UnsafeSourcePath,
                    "gf.version.build_info.source_failed",
                    UnsafeMessage)),
                new VersionBuildInfoLoadOptions(UnsafeSourcePath))
            .GetAwaiter()
            .GetResult();

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.SourceFailure,
            "gf.version.build_info.source_failed");
        TestAssert.Equal("[redacted]", result.SourcePath);
        TestAssert.Equal("[redacted]", result.Diagnostics[0].Context["source_path"]);
        TestAssert.Equal("[redacted]", result.Diagnostics[0].Context["source_message"]);
        AssertDiagnosticDoesNotContain(result.Diagnostics[0], UnsafeSourcePath);
        AssertDiagnosticDoesNotContain(result.Diagnostics[0], UnsafeMessage);
    }

    public static void UnsafeSourceErrorCodeFallsBackToStableDiagnosticCode()
    {
        const string UnsafeErrorCode = "/Users/example/.tokens/source failure sk-live-secret";
        var result = new VersionBuildInfoMetadataLoader()
            .LoadFromSourceAsync(new StubBuildInfoSource(VersionBuildInfoSourceReadResult.Failed(
                VersionBuildInfoSchema.DefaultResourcePath,
                UnsafeErrorCode,
                "Source failed without sensitive details.")))
            .GetAwaiter()
            .GetResult();

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.SourceFailure,
            "gf.version.build_info.source_failed");
        AssertDiagnosticDoesNotContain(result.Diagnostics[0], UnsafeErrorCode);
    }

    public static void SecretLikeValuesAreRejectedAndRedacted()
    {
        const string Secret = "Bearer sk-live-secret-value";
        var json = VersionBuildInfoMetadataTests.ValidJson()
            .Replace("\"build_id\": \"build-20260706-a\"", $"\"build_id\": \"{Secret}\"", StringComparison.Ordinal);
        var result = new VersionBuildInfoMetadataLoader().LoadJson(json);

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.SecretValue,
            "gf.version.build_info.secret_value");
        TestAssert.Equal(VersionBuildInfoSchema.BuildIdField, result.Diagnostics[0].Context["field_name"]);
        TestAssert.Equal("[redacted]", result.Diagnostics[0].Context["actual_value"]);
        AssertDiagnosticDoesNotContain(result.Diagnostics[0], Secret);

        var keyResult = new VersionBuildInfoMetadataLoader().LoadJson(
            VersionBuildInfoMetadataTests.ValidJson().Replace(
                "\"build_mode\": \"qa\"",
                "\"build_mode\": \"qa\",\n  \"api_token\": \"redacted-by-key\"",
                StringComparison.Ordinal));
        AssertFailedDiagnostic(
            keyResult,
            VersionBuildInfoLoadStatus.SecretValue,
            "gf.version.build_info.secret_value");
        TestAssert.Equal("api_token", keyResult.Diagnostics[0].Context["field_name"]);
    }

    public static void InvalidSchemaProducesStableDiagnostic()
    {
        var json = VersionBuildInfoMetadataTests.ValidJson()
            .Replace("\"schema_version\": 1", "\"schema_version\": 99", StringComparison.Ordinal);
        var result = new VersionBuildInfoMetadataLoader().LoadJson(json);

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.InvalidSchema,
            "gf.version.build_info.unsupported_schema");
        TestAssert.Equal("1", result.Diagnostics[0].Context["expected_value"]);
        TestAssert.Equal("99", result.Diagnostics[0].Context["actual_value"]);
    }

    public static void BooleanMetadataFlagsWithWrongTypesFailSchema()
    {
        var json = VersionBuildInfoMetadataTests.ValidJson().Replace(
            "\"build_mode\": \"qa\"",
            "\"build_mode\": \"qa\",\n  \"is_placeholder\": \"false\"",
            StringComparison.Ordinal);
        var result = new VersionBuildInfoMetadataLoader().LoadJson(json);

        AssertFailedDiagnostic(
            result,
            VersionBuildInfoLoadStatus.InvalidSchema,
            "gf.version.build_info.invalid_field_type");
        TestAssert.Equal(VersionBuildInfoSchema.IsPlaceholderField, result.Diagnostics[0].Context["field_name"]);
        TestAssert.Equal("boolean", result.Diagnostics[0].Context["expected_type"]);
    }

    private static void AssertFailedDiagnostic(
        VersionBuildInfoLoadResult result,
        VersionBuildInfoLoadStatus expectedStatus,
        string expectedCode)
    {
        TestAssert.True(!result.Succeeded, "Invalid build-info metadata should not report success.");
        TestAssert.Equal(expectedStatus, result.Status);
        TestAssert.True(result.VersionInfo is null, "Failed load should not expose version info.");
        TestAssert.Equal(1, result.Diagnostics.Count);
        TestAssert.Equal(expectedCode, result.Diagnostics[0].Code);
        TestAssert.Equal("GF-VERSION", result.Diagnostics[0].SystemId);
        TestAssert.True(result.Diagnostics[0].RelatedAdrIds.Contains("ADR-0019"), "Diagnostic should link ADR-0019.");
        TestAssert.True(result.Diagnostics[0].RelatedAdrIds.Contains("ADR-0016"), "Diagnostic should link ADR-0016.");
        TestAssert.True(result.Diagnostics[0].RelatedAdrIds.Contains("ADR-0020"), "Diagnostic should link ADR-0020.");
        TestAssert.True(result.Diagnostics[0].Actions.Count > 0, "Diagnostic should include remediation action.");
    }

    private static void AssertDiagnosticDoesNotContain(FrameworkDiagnosticRecord diagnostic, string forbidden)
    {
        TestAssert.True(!diagnostic.Message.Contains(forbidden, StringComparison.Ordinal), "Diagnostic message should not leak raw unsafe values.");
        TestAssert.True(!diagnostic.Title.Contains(forbidden, StringComparison.Ordinal), "Diagnostic title should not leak raw unsafe values.");
        foreach (var value in diagnostic.Context.Values)
        {
            TestAssert.True(
                !value.Contains(forbidden, StringComparison.Ordinal),
                "Diagnostic context should not leak raw unsafe values.");
        }
    }

    private sealed class StubBuildInfoSource : IVersionBuildInfoSource
    {
        private readonly VersionBuildInfoSourceReadResult _result;

        public StubBuildInfoSource(VersionBuildInfoSourceReadResult result)
        {
            _result = result;
        }

        public string SourcePath => _result.SourcePath;

        public Task<VersionBuildInfoSourceReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_result);
        }
    }
}
