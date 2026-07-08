namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Runtime GF-VERSION service that owns immutable build identity and compatibility checks.
/// </summary>
public sealed class VersionService : IVersionService, IDiagnosticReporter
{
    private static readonly FrameworkVersionInfo FallbackVersion = new(
        "0.0.0-framework",
        "0.0.0-app",
        "local-editor-fallback",
        "config-unavailable",
        "resource-manifest-unavailable",
        "dev",
        "local",
        "editor",
        VersionBuildMode.Editor);

    private readonly IVersionBuildInfoSource _source;
    private readonly VersionBuildInfoMetadataLoader _loader;
    private VersionHealthSnapshot _snapshot;
    private ISettingsService? _settingsService;
    private bool _reporterRegistered;

    /// <summary>Creates a GF-VERSION service from a build-info source adapter.</summary>
    public VersionService(IVersionBuildInfoSource source, VersionBuildInfoMetadataLoader? loader = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _loader = loader ?? new VersionBuildInfoMetadataLoader();
        _snapshot = new VersionHealthSnapshot(
            FallbackVersion,
            VersionBuildInfoLoadStatus.SourceFailure,
            _source.SourcePath,
            isPlaceholder: true,
            releaseAuthoritative: false,
            schemaVersion: null,
            diagnostics: null);
    }

    /// <inheritdoc />
    public string ServiceName => "GF-VERSION";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(ISettingsService)];

    /// <inheritdoc />
    public string ReporterId => "gf.version.health";

    /// <inheritdoc />
    public string SystemId => "GF-VERSION";

    /// <inheritdoc />
    public FrameworkVersionInfo Current => _snapshot.Current;

    /// <inheritdoc />
    public async Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _settingsService = context.Services.TryGet<ISettingsService>(out var settings) ? settings : null;
        RegisterReporter(context.Diagnostics);

        var result = await _loader
            .LoadFromSourceAsync(_source, new VersionBuildInfoLoadOptions(_source.SourcePath), cancellationToken)
            .ConfigureAwait(false);
        var diagnostics = result.Diagnostics.ToArray();
        foreach (var diagnostic in diagnostics)
        {
            Emit(context.Diagnostics, diagnostic);
        }

        _snapshot = new VersionHealthSnapshot(
            result.VersionInfo ?? FallbackVersion,
            result.Status,
            result.SourcePath,
            result.Succeeded ? result.IsPlaceholder : true,
            result.Succeeded && result.ReleaseAuthoritative,
            result.SchemaVersion,
            diagnostics);
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _settingsService = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public VersionCompatibilityResult CheckResourceManifest(VersionResourceManifestInfo manifestInfo)
    {
        return VersionResourceManifestCompatibility.Check(Current, manifestInfo);
    }

    /// <inheritdoc />
    public VersionCompatibilityResult CheckEndpoint(VersionEndpointProfile endpointProfile)
    {
        return VersionEndpointCompatibility.Check(Current, endpointProfile);
    }

    /// <inheritdoc />
    public VersionCompatibilityResult CheckEnvironment(
        string environmentId,
        VersionEnvironmentPolicyOptions? options = null)
    {
        return VersionEnvironmentPolicy.CheckEnvironmentAllowed(Current, environmentId, options);
    }

    /// <inheritdoc />
    public VersionEnvironmentResolutionResult ResolveActiveEnvironment(
        VersionEnvironmentPolicyOptions? options = null)
    {
        return VersionEnvironmentPolicy.Resolve(Current, _settingsService, options);
    }

    /// <summary>Gets a plain health snapshot for evidence and diagnostics.</summary>
    public VersionHealthSnapshot GetHealthSnapshot()
    {
        return _snapshot;
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapshot = GetHealthSnapshot();
        var status = snapshot.MetadataLoaded ? HealthStatus.Healthy : HealthStatus.Degraded;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"GF-VERSION metadata load status: {snapshot.LoadStatus}; channel={snapshot.Current.Channel}; environment={snapshot.Current.Environment}; buildMode={snapshot.Current.BuildMode}.",
            snapshot.Diagnostics);
    }

    private void RegisterReporter(IFrameworkDiagnostics diagnostics)
    {
        if (_reporterRegistered || diagnostics is not IDiagnosticsService diagnosticsService)
        {
            return;
        }

        diagnosticsService.RegisterReporter(this);
        _reporterRegistered = true;
    }

    private static void Emit(IFrameworkDiagnostics diagnostics, FrameworkDiagnosticRecord record)
    {
        switch (diagnostics)
        {
            case IDiagnosticsService service:
                service.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                diagnostics.Warn(record.Code, record.Message);
                break;
        }
    }
}
