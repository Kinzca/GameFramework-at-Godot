using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>ProjectDefault-owned Luban table declarations and package paths.</summary>
public static class ProjectDefaultGeneratedConfig
{
    public const string InstalledPackageBin = "addons/game_framework_project_default/generated/config/bin/";
    public const string SourcePackageBin = "packages/project_default/payload/generated/config/bin/";

    public static ConfigGeneratedTablesLoadOptions CreateLoadOptions(string projectRootPath)
    {
        return new ConfigGeneratedTablesLoadOptions(projectRootPath, Array.AsReadOnly(
        [
            Table("common_config", "cfg.Common.Config", ConfigGeneratedTableDefinition.GeneratedConfigBinDirectory, FrameworkPackageCategory.Core, true),
            Table("projectdefault_startupconfig", "cfg.ProjectDefault.StartupConfig", InstalledPackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_cn", "cfg.L10N.Localize_CN", InstalledPackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_en", "cfg.L10N.Localize_EN", InstalledPackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_tw", "cfg.L10N.Localize_TW", InstalledPackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_jp", "cfg.L10N.Localize_JP", InstalledPackageBin, FrameworkPackageCategory.ProjectDefault, false)
        ]));
    }

    /// <summary>Creates load options for repository tests that execute directly against the package source.</summary>
    public static ConfigGeneratedTablesLoadOptions CreateSourcePackageLoadOptions(string projectRootPath)
    {
        return new ConfigGeneratedTablesLoadOptions(projectRootPath, Array.AsReadOnly(
        [
            Table("common_config", "cfg.Common.Config", ConfigGeneratedTableDefinition.GeneratedConfigBinDirectory, FrameworkPackageCategory.Core, true),
            Table("projectdefault_startupconfig", "cfg.ProjectDefault.StartupConfig", SourcePackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_cn", "cfg.L10N.Localize_CN", SourcePackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_en", "cfg.L10N.Localize_EN", SourcePackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_tw", "cfg.L10N.Localize_TW", SourcePackageBin, FrameworkPackageCategory.ProjectDefault, false),
            Table("l10n_localize_jp", "cfg.L10N.Localize_JP", SourcePackageBin, FrameworkPackageCategory.ProjectDefault, false)
        ]));
    }

    private static ConfigGeneratedTableDefinition Table(string key, string typeName, string directory,
        FrameworkPackageCategory category, bool requiredForCoreBoot)
    {
        return new ConfigGeneratedTableDefinition(key, typeName, directory + key + ".bytes", category, requiredForCoreBoot);
    }
}
