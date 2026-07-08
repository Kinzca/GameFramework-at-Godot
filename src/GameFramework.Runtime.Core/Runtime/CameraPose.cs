namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter-neutral camera pose.
/// </summary>
public sealed record CameraPose
{
    /// <summary>Creates a plain camera pose.</summary>
    public CameraPose(
        float positionX,
        float positionY,
        float positionZ,
        float rotationX,
        float rotationY,
        float rotationZ,
        float zoomOrFov)
    {
        ValidateFinite(positionX, nameof(positionX));
        ValidateFinite(positionY, nameof(positionY));
        ValidateFinite(positionZ, nameof(positionZ));
        ValidateFinite(rotationX, nameof(rotationX));
        ValidateFinite(rotationY, nameof(rotationY));
        ValidateFinite(rotationZ, nameof(rotationZ));
        ValidateFinite(zoomOrFov, nameof(zoomOrFov));

        if (zoomOrFov <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(zoomOrFov), "Camera zoom or field-of-view must be positive and finite.");
        }

        PositionX = positionX;
        PositionY = positionY;
        PositionZ = positionZ;
        RotationX = rotationX;
        RotationY = rotationY;
        RotationZ = rotationZ;
        ZoomOrFov = zoomOrFov;
    }

    /// <summary>Gets the X position.</summary>
    public float PositionX { get; }

    /// <summary>Gets the Y position.</summary>
    public float PositionY { get; }

    /// <summary>Gets the Z position.</summary>
    public float PositionZ { get; }

    /// <summary>Gets the X rotation value.</summary>
    public float RotationX { get; }

    /// <summary>Gets the Y rotation value.</summary>
    public float RotationY { get; }

    /// <summary>Gets the Z rotation value.</summary>
    public float RotationZ { get; }

    /// <summary>Gets the adapter-neutral zoom or field-of-view value.</summary>
    public float ZoomOrFov { get; }

    /// <summary>Gets an origin pose using a unit zoom value.</summary>
    public static CameraPose Origin { get; } = new(0f, 0f, 0f, 0f, 0f, 0f, 1f);

    private static void ValidateFinite(float value, string parameterName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Camera pose values must be finite.");
        }
    }
}
