namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes the family of objects managed by an object-pool descriptor.
/// </summary>
public enum PoolObjectKind
{
    /// <summary>Plain managed C# objects created and reset by Core-owned pool logic.</summary>
    ManagedObject = 0,

    /// <summary>Scene-node instances managed behind a Godot-facing adapter in later stories.</summary>
    SceneNode = 1
}
