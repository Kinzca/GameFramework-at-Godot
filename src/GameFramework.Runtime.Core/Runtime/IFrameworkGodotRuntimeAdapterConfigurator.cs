using Godot;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Optional Godot-facing startup extension hook for configuring runtime adapters before Core boot.
/// </summary>
public interface IFrameworkGodotRuntimeAdapterConfigurator
{
    /// <summary>Configures adapter instances that need the live Godot root node.</summary>
    void ConfigureGodotRuntimeAdapters(Node rootNode, FrameworkRootRuntime runtime);
}
