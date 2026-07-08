namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned UI lifecycle boundary used by default and replaceable presentation adapters.
/// </summary>
public interface IUiService : IFrameworkService
{
    /// <summary>Opens a UI surface identified by a stable key.</summary>
    Task<UiOpenResult> OpenAsync(
        string uiKey,
        UiOpenOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Closes a UI instance by handle.</summary>
    Task<UiCloseResult> CloseAsync(
        UiHandle handle,
        UiCloseOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Closes the active UI instance for a stable key.</summary>
    Task<UiCloseResult> CloseByKeyAsync(
        string uiKey,
        UiCloseOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Returns whether a UI key currently has an open instance.</summary>
    bool IsOpen(string uiKey);

    /// <summary>Gets a plain snapshot of currently open UI handles.</summary>
    IReadOnlyList<UiHandle> OpenHandles { get; }
}
