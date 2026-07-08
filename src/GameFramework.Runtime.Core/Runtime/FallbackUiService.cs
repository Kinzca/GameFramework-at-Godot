namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback UI service that preserves boot when no concrete adapter is installed.
/// </summary>
public sealed class FallbackUiService : IUiService
{
    private static readonly IReadOnlyList<UiHandle> EmptyHandles = Array.Empty<UiHandle>();
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();

    /// <inheritdoc />
    public string ServiceName => "GF-UI";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public IReadOnlyList<UiHandle> OpenHandles => EmptyHandles;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<UiOpenResult> OpenAsync(
        string uiKey,
        UiOpenOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var effectiveOptions = options ?? new UiOpenOptions();
        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiOpenResult.InvalidKey(uiKey, effectiveOptions.Layer, TimeSpan.Zero);
            EmitInvalidKey(invalid.UiKey, "UI open rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        var result = UiOpenResult.AdapterUnavailable(normalizedKey, effectiveOptions.Layer, TimeSpan.Zero);
        EmitAdapterUnavailable(result.UiKey, result.Layer, "UI open fallback no-op", result.Message);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<UiCloseResult> CloseAsync(
        UiHandle handle,
        UiCloseOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);
        _ = options;

        var result = UiCloseResult.UnknownHandle(handle, TimeSpan.Zero);
        EmitCloseDiagnostic(result.ErrorCode!, "UI close fallback no-op", result.Message, result.UiKey);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<UiCloseResult> CloseByKeyAsync(
        string uiKey,
        UiCloseOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = options;

        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiCloseResult.InvalidKey(uiKey, TimeSpan.Zero);
            EmitInvalidKey(invalid.UiKey, "UI close rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        var result = UiCloseResult.NotOpen(normalizedKey, TimeSpan.Zero);
        EmitCloseDiagnostic(result.ErrorCode!, "UI close fallback no-op", result.Message, result.UiKey);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public bool IsOpen(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out _) && OpenHandles.Count > 0;
    }

    private void EmitInvalidKey(string uiKey, string title, string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.ui.key.invalid",
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Use a stable UI key",
                    "Pass a lowercase dotted UI key registered by the active UI adapter or resource catalog.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-013", "TR-systems-index-021"]);
    }

    private void EmitAdapterUnavailable(string uiKey, UiLayer layer, string title, string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.ui.adapter.unavailable",
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["layer"] = layer.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register UI adapter",
                    "Install or register a Project Default UI adapter before startup procedures need visible UI.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-013", "TR-systems-index-021"]);
    }

    private void EmitCloseDiagnostic(string code, string title, string message, string uiKey)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Info,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect UI lifecycle",
                    "Verify that the caller closes only handles returned by the active UI adapter.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-013", "TR-systems-index-021"]);
    }
}
