using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Consumes Project Default confirm/cancel events and drives the already-open FairyGUI Home/Guide stack.
/// </summary>
public sealed class DefaultFlowInputNavigationRuntimeConsumer : IDisposable
{
    private readonly object _sync = new();
    private readonly FairyGuiUiFormTemplateStackIntegration _flow;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly IDefaultUiThreadDispatcher _uiThreadDispatcher;
    private readonly IProjectDefaultCapabilityOperationStore? _operationStore;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly IEventSubscription _subscription;
    private Task _lastOperation = Task.CompletedTask;
    private Task? _stopTask;
    private bool _disposed;

    /// <summary>Creates and activates the runtime input-navigation consumer.</summary>
    public DefaultFlowInputNavigationRuntimeConsumer(
        FairyGuiUiFormTemplateStackIntegration flow,
        IEventBus eventBus,
        IDefaultUiThreadDispatcher uiThreadDispatcher,
        IFrameworkDiagnostics? diagnostics = null,
        IProjectDefaultCapabilityOperationStore? operationStore = null)
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        ArgumentNullException.ThrowIfNull(eventBus);
        _uiThreadDispatcher = uiThreadDispatcher ?? throw new ArgumentNullException(nameof(uiThreadDispatcher));
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _operationStore = operationStore;
        _subscription = eventBus.Subscribe<InputActionTriggeredEvent>(
            this,
            OnInputActionTriggered,
            new EventSubscriptionOptions(diagnosticName: "project-default-runtime-input-navigation"));
    }

    /// <summary>Gets the latest queued navigation task for deterministic tests and shutdown coordination.</summary>
    public Task LastOperation
    {
        get
        {
            lock (_sync)
            {
                return _lastOperation;
            }
        }
    }

    private void OnInputActionTriggered(InputActionTriggeredEvent evt)
    {
        if (evt.ActionKey is not InputDefaultActionKeys.Confirm and not InputDefaultActionKeys.Cancel)
        {
            return;
        }

        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _lastOperation = ConsumeAfterAsync(_lastOperation, evt.ActionKey);
        }
    }

    private async Task ConsumeAfterAsync(Task previousOperation, string actionKey)
    {
        var cancellationToken = _lifetimeCancellation.Token;
        try
        {
            await previousOperation.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await _uiThreadDispatcher.DispatchAsync(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var activeRouteId = _flow.Router.ActiveScreen?.RouteId;
                FairyGuiTemplateUiFormNavigationResult? result = null;
                string operation;
                if (string.Equals(actionKey, InputDefaultActionKeys.Confirm, StringComparison.Ordinal) &&
                    string.Equals(activeRouteId, FairyGuiUiFormTemplateStackIntegration.HomeRouteId, StringComparison.Ordinal))
                {
                    operation = "confirm_home_to_guide";
                    result = await _flow.NavigateHomeToGuideAsync(cancellationToken);
                }
                else if (string.Equals(actionKey, InputDefaultActionKeys.Cancel, StringComparison.Ordinal) &&
                    string.Equals(activeRouteId, FairyGuiUiFormTemplateStackIntegration.GuideRouteId, StringComparison.Ordinal))
                {
                    operation = "cancel_guide_to_home";
                    result = await _flow.NavigateGuideToHomeAsync(cancellationToken);
                }
                else
                {
                    return;
                }

                Record(operation, result);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            _diagnostics.Warn(
                "gf.input.default_flow.navigation_exception",
                "Project Default input navigation threw " + exception.GetType().Name +
                "; the current UI route remains usable.");
            _operationStore?.Record(ProjectDefaultCapabilityOperationResult.Failed(
                "UI",
                "input_navigation",
                "Exception",
                "gf.input.default_flow.navigation_exception",
                "Project Default input navigation failed without affecting Core boot."));
        }
    }

    private void Record(string operation, FairyGuiTemplateUiFormNavigationResult result)
    {
        var normalized = result.Succeeded
            ? ProjectDefaultCapabilityOperationResult.Completed(
                "UI",
                operation,
                result.Status.ToString(),
                result.Message)
            : ProjectDefaultCapabilityOperationResult.Failed(
                "UI",
                operation,
                result.Status.ToString(),
                result.ErrorCode ?? "gf.input.default_flow.navigation_failed",
                result.Message);
        _operationStore?.Record(normalized);
        if (!result.Succeeded)
        {
            _diagnostics.Warn(
                normalized.ErrorCode!,
                "Project Default input navigation did not complete; the current UI route remains usable. " + result.Message);
        }
    }

    /// <summary>Cancels and drains queued navigation before releasing the event subscription.</summary>
    public Task StopAsync()
    {
        lock (_sync)
        {
            if (_stopTask is not null)
            {
                return _stopTask;
            }

            if (_disposed)
            {
                return Task.CompletedTask;
            }

            _disposed = true;
            _subscription.Dispose();
            _lifetimeCancellation.Cancel();
            _stopTask = StopCoreAsync(_lastOperation);
            return _stopTask;
        }
    }

    private async Task StopCoreAsync(Task lastOperation)
    {
        try
        {
            await lastOperation.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_lifetimeCancellation.IsCancellationRequested)
        {
        }
        finally
        {
            _lifetimeCancellation.Dispose();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _ = StopAsync();
    }
}
