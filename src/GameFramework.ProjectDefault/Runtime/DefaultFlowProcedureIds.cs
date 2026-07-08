using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Stable Procedure ids owned by the Project Default startup flow.
/// </summary>
public static class DefaultFlowProcedureIds
{
    /// <summary>Gets the Project Default bootstrap Procedure id.</summary>
    public const string Bootstrap = "default.bootstrap";

    /// <summary>Gets the Project Default config/settings Procedure id.</summary>
    public const string ConfigSettings = "default.config_settings";

    /// <summary>Gets the Project Default loading Procedure id.</summary>
    public const string Loading = "default.loading";

    /// <summary>Gets the Project Default enter-main Procedure id.</summary>
    public const string EnterMain = "default.enter_main";
}
