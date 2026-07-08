namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain camera transition state.
/// </summary>
public enum CameraTransitionState
{
    /// <summary>No transition state is available.</summary>
    Unknown = 0,

    /// <summary>No camera transition is active.</summary>
    Idle = 1,

    /// <summary>A camera activation transition is active.</summary>
    Activating = 2,

    /// <summary>A camera move or blend transition is active.</summary>
    Moving = 3,

    /// <summary>A camera follow transition is active.</summary>
    Following = 4,

    /// <summary>A camera shake command is active.</summary>
    Shaking = 5
}
