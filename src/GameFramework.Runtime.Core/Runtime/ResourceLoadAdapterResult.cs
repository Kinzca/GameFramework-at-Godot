namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Adapter-layer load result. Diagnostics must not echo the adapter-owned resource object.
/// </summary>
public sealed record ResourceLoadAdapterResult
{
    private ResourceLoadAdapterResult(
        bool succeeded,
        ResourceLoadAdapterStatus status,
        object? resource,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported resource load adapter status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (succeeded && resource is null)
        {
            throw new ArgumentException("Successful resource adapter loads must include a resource object.", nameof(resource));
        }

        if (!succeeded && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed resource adapter loads must include a stable error code.", nameof(errorCode));
        }

        Succeeded = succeeded;
        Status = status;
        Resource = resource;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the adapter produced a resource object.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the plain adapter status.</summary>
    public ResourceLoadAdapterStatus Status { get; }

    /// <summary>Gets the adapter-owned resource object. This value must not be copied into diagnostics.</summary>
    public object? Resource { get; }

    /// <summary>Gets a stable diagnostic code when the adapter failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable plain message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful adapter result.</summary>
    public static ResourceLoadAdapterResult Loaded(object resource, string message = "Resource adapter loaded the requested resource.")
    {
        ArgumentNullException.ThrowIfNull(resource);
        return new ResourceLoadAdapterResult(
            true,
            ResourceLoadAdapterStatus.Loaded,
            resource,
            errorCode: null,
            message);
    }

    /// <summary>Creates a failed adapter result.</summary>
    public static ResourceLoadAdapterResult Failed(string errorCode, string message)
    {
        return new ResourceLoadAdapterResult(
            false,
            ResourceLoadAdapterStatus.Failed,
            resource: null,
            errorCode,
            message);
    }
}
