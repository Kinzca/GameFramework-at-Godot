namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-owned clock domain used by scheduled timer work.
/// </summary>
public enum FrameworkClock
{
    /// <summary>Gameplay clock affected by framework gameplay pause and time scale.</summary>
    GameplayScaled,

    /// <summary>Realtime clock that can run without gameplay time scale when policy allows it.</summary>
    RealtimeUnscaled,

    /// <summary>Physics clock driven by the framework physics tick.</summary>
    PhysicsScaled
}
