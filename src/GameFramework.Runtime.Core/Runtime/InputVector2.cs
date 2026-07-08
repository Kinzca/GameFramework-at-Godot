namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain two-axis input vector that avoids exposing engine vector types from Core contracts.
/// </summary>
public readonly record struct InputVector2(float X, float Y)
{
    /// <summary>Gets the zero vector.</summary>
    public static InputVector2 Zero { get; } = new(0f, 0f);
}
