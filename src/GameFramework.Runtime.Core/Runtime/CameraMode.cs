namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain framework camera mode.
/// </summary>
public enum CameraMode
{
    /// <summary>No camera mode is available.</summary>
    Unknown = 0,

    /// <summary>The camera service is idle.</summary>
    Idle = 1,

    /// <summary>The camera service is using a named camera.</summary>
    Camera = 2,

    /// <summary>The camera service is following a target.</summary>
    FollowTarget = 3,

    /// <summary>The camera service is using a direct pose.</summary>
    Pose = 4
}
