namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned default action keys shared by input profiles and default adapters.
/// </summary>
public static class InputDefaultActionKeys
{
    /// <summary>Default confirm action key.</summary>
    public const string Confirm = "default.confirm";

    /// <summary>Default cancel/back action key.</summary>
    public const string Cancel = "default.cancel";

    /// <summary>Default pause action key.</summary>
    public const string Pause = "default.pause";

    /// <summary>Default horizontal movement axis action key.</summary>
    public const string MoveX = "default.move.x";

    /// <summary>Default vertical movement axis action key.</summary>
    public const string MoveY = "default.move.y";

    private static readonly string[] CoreRequiredActions =
    [
        Confirm,
        Cancel,
        Pause,
        MoveX,
        MoveY
    ];

    private static readonly IReadOnlyList<string> ReadOnlyCoreRequiredActions = Array.AsReadOnly(CoreRequiredActions);

    /// <summary>Gets required default actions in deterministic validation order.</summary>
    public static IReadOnlyList<string> RequiredCoreActions => ReadOnlyCoreRequiredActions;
}
