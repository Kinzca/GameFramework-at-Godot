namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes the phase of a Procedure transition.
/// </summary>
public enum ProcedureTransitionState
{
    /// <summary>No transition is running.</summary>
    None,

    /// <summary>The current procedure exit guard is being validated.</summary>
    ValidatingExit,

    /// <summary>The current procedure is exiting.</summary>
    ExitingCurrent,

    /// <summary>The next procedure enter guard is being validated.</summary>
    ValidatingEnter,

    /// <summary>The next procedure is entering.</summary>
    EnteringNext,

    /// <summary>The transition completed.</summary>
    Completed,

    /// <summary>The transition failed.</summary>
    Failed
}
