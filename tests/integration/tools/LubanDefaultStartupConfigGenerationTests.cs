using System.Diagnostics;
using System.IO.Compression;

internal static class LubanDefaultStartupConfigGenerationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md";
    private const string SourceRelativePath = "Luban/Config/Datas/ProjectDefault/default_startup_config.xlsx";
    private const string TablesRelativePath = "Luban/Config/Datas/__tables__.xlsx";
    private const string GeneratedCodeRelativePath = "packages/project_default/payload/generated/config/ProjectDefault/DefaultStartupConfig.cs";
    private const string GeneratedTableRelativePath = "packages/project_default/payload/generated/config/ProjectDefault/StartupConfig.cs";
    private const string GeneratedBytesRelativePath = "packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes";

    private static readonly string[] GeneratedRuntimeCodeRelativePaths =
    [
        "addons/game_framework/generated/config/Tables.cs",
        "addons/game_framework/generated/config/Common/Config.cs",
        "addons/game_framework/generated/config/Common/GameConfig.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityActorInfo.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityActorInfoConfig.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityBaseInfo.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityBaseInfoConfig.cs",
        "packages/project_default/payload/generated/config/L10N/LocalizeConfig.cs",
        "packages/project_default/payload/generated/config/L10N/LocalizeConfig_CN.cs",
        "packages/project_default/payload/generated/config/L10N/LocalizeConfig_EN.cs",
        "packages/project_default/payload/generated/config/L10N/LocalizeConfig_TW.cs",
        "packages/project_default/payload/generated/config/L10N/LocalizeConfig_JP.cs",
        "packages/project_default/payload/generated/config/L10N/Localize_CN.cs",
        "packages/project_default/payload/generated/config/L10N/Localize_EN.cs",
        "packages/project_default/payload/generated/config/L10N/Localize_TW.cs",
        "packages/project_default/payload/generated/config/L10N/Localize_JP.cs",
        "addons/game_framework/generated/config/Music/MusicItem.cs",
        "addons/game_framework/generated/config/Music/TbMusicItem.cs",
        "packages/project_default/payload/generated/config/ProjectDefault/DefaultStartupConfig.cs",
        "packages/project_default/payload/generated/config/ProjectDefault/StartupConfig.cs",
        "addons/game_framework/generated/config/vector2.cs",
        "addons/game_framework/generated/config/vector3.cs",
        "addons/game_framework/generated/config/vector4.cs"
    ];

    private static readonly string[] GeneratedRuntimeBytesRelativePaths =
    [
        "addons/game_framework/generated/config/bin/common_config.bytes",
        "addons/game_framework/generated/config/bin/entityconfig_entityactorinfo.bytes",
        "addons/game_framework/generated/config/bin/entityconfig_entitybaseinfo.bytes",
        "packages/project_default/payload/generated/config/bin/l10n_localize_cn.bytes",
        "packages/project_default/payload/generated/config/bin/l10n_localize_en.bytes",
        "packages/project_default/payload/generated/config/bin/l10n_localize_tw.bytes",
        "packages/project_default/payload/generated/config/bin/l10n_localize_jp.bytes",
        "addons/game_framework/generated/config/bin/music_tbmusicitem.bytes",
        "packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes"
    ];

    private static readonly string[] ForbiddenPlainDataTokens =
    [
        "res://",
        ".tscn",
        "Godot.Node",
        "Node",
        "Resource",
        "Variant",
        "PackedScene",
        "FairyGUI",
        "SoundManager",
        "UnityEngine",
        "UnityGameFramework",
        "Assets/",
        "AssetRaw",
        "Client/Assets",
        "GameMain",
        "HotFix"
    ];

    public static void DefaultStartupConfigSourceAndRegistrationExist()
    {
        var sourceText = ReadXlsxText(SourceRelativePath);
        var tablesText = ReadXlsxText(TablesRelativePath);

        RequireContains(sourceText, "config_id", "DefaultStartupConfig source should define a stable config id.");
        RequireContains(sourceText, "loading_scene_key", "DefaultStartupConfig source should define Loading scene key field.");
        RequireContains(sourceText, "main_menu_scene_key", "DefaultStartupConfig source should define MainMenu scene key field.");
        RequireContains(sourceText, "loading_ui_key", "DefaultStartupConfig source should define Loading UI key field.");
        RequireContains(sourceText, "startup_procedure_id", "DefaultStartupConfig source should define startup Procedure id field.");
        RequireContains(tablesText, "ProjectDefault.StartupConfig", "Luban tables registry should register the Project Default startup table.");
        RequireContains(tablesText, "DefaultStartupConfig", "Luban tables registry should use DefaultStartupConfig as the value type.");
        RequireContains(tablesText, "ProjectDefault/default_startup_config.xlsx", "Luban tables registry should point at the Project Default source workbook.");
    }

    public static void DefaultStartupConfigUsesSceneKeysAndPlainValuesOnly()
    {
        var sourceText = ReadXlsxText(SourceRelativePath);

        RequireContains(sourceText, "scene.default.loading", "Startup config should reference the Loading scene by stable key.");
        RequireContains(sourceText, "scene.default.main_menu", "Startup config should reference MainMenu by stable key.");
        RequireContains(sourceText, "ui.default.loading", "Startup config should reference the Loading UI by stable key.");
        RequireContains(sourceText, "locale.zh_cn", "Startup config should keep locale as a stable plain key.");
        RequireContains(sourceText, "adapter.local", "Startup config should keep adapter profile as a stable plain key.");
        RequireContains(sourceText, "default.bootstrap", "Startup config should keep startup Procedure as a stable plain id.");

        foreach (var forbidden in ForbiddenPlainDataTokens)
        {
            RejectContains(sourceText, forbidden, $"DefaultStartupConfig source should not contain forbidden runtime/object token `{forbidden}`.");
        }
    }

    public static void DefaultStartupConfigGeneratedArtifactsExistInGodotOutputPaths()
    {
        var root = TestRepository.FindRepositoryRoot();

        foreach (var relativePath in GeneratedRuntimeCodeRelativePaths.Concat(GeneratedRuntimeBytesRelativePaths))
        {
            AssertGeneratedFile(root, relativePath);
        }

        TestAssert.True(
            !GeneratedCodeRelativePath.Contains("ccgs-data", StringComparison.Ordinal) &&
            !GeneratedBytesRelativePath.Contains("ccgs-data", StringComparison.Ordinal),
            "Generated runtime artifacts should live in Godot packaged output paths, not ignored ccgs-data.");
    }

    public static void GeneratedRuntimeBytesAreCommitEligible()
    {
        var root = TestRepository.FindRepositoryRoot();

        foreach (var relativePath in GeneratedRuntimeBytesRelativePaths)
        {
            var exitCode = RunGitCheckIgnore(root, relativePath);
            TestAssert.True(exitCode == 1, "Generated Luban runtime bytes should not be ignored by Git: " + relativePath);
        }
    }

    public static void GeneratedTablesReadMinimalStartupConfigBytes()
    {
        var tables = new cfg.Tables(LoadGeneratedByteBuf);
        var startup = tables.StartupConfig;

        TestAssert.Equal("default", startup.ConfigId);
        TestAssert.Equal("scene.default.loading", startup.LoadingSceneKey);
        TestAssert.Equal("scene.default.main_menu", startup.MainMenuSceneKey);
        TestAssert.Equal("ui.default.loading", startup.LoadingUiKey);
        TestAssert.Equal("locale.zh_cn", startup.LocaleKey);
        TestAssert.Equal("adapter.local", startup.AdapterProfile);
        TestAssert.Equal("default.bootstrap", startup.StartupProcedureId);
        TestAssert.True(startup.UseLoadingScene, "Startup config should enable the minimal Loading scene bridge.");
    }

    public static void GeneratedProjectDefaultArtifactsStayPlain()
    {
        var generatedConfig = ReadRepositoryFile(GeneratedCodeRelativePath);
        var generatedTable = ReadRepositoryFile(GeneratedTableRelativePath);

        RequireContains(generatedConfig, "public sealed partial class DefaultStartupConfig", "Generated value object should exist.");
        RequireContains(generatedTable, "public partial class StartupConfig", "Generated one-mode table wrapper should exist.");
        RequireContains(generatedTable, "public string LoadingSceneKey", "Generated table should expose LoadingSceneKey.");
        RequireContains(generatedTable, "public string MainMenuSceneKey", "Generated table should expose MainMenuSceneKey.");
        RequireContains(generatedTable, "public string LoadingUiKey", "Generated table should expose LoadingUiKey.");

        foreach (var forbidden in ForbiddenPlainDataTokens)
        {
            foreach (var relativePath in GeneratedRuntimeCodeRelativePaths)
            {
                RejectContains(ReadRepositoryFile(relativePath), forbidden, $"Generated C# should not contain forbidden token `{forbidden}`: {relativePath}");
            }

            foreach (var relativePath in GeneratedRuntimeBytesRelativePaths)
            {
                if (relativePath.Contains("/l10n_", StringComparison.Ordinal))
                {
                    continue;
                }

                RejectBytesContain(ReadRepositoryBytes(relativePath), forbidden, $"Generated bytes should not contain forbidden token `{forbidden}`: {relativePath}");
            }
        }
    }

    public static void StoryThreeEvidenceDocumentsGenerationAndRuntimeBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Story 003: Minimal DefaultStartupConfig Source And Generated Artifacts", "Evidence should include Story 003 section.");
        RequireContains(evidence, "| `Luban/Config/Datas/ProjectDefault/default_startup_config.xlsx` | PRESENT |", "Evidence should record the source workbook.");
        RequireContains(evidence, "| `addons/game_framework/generated/config/ProjectDefault/DefaultStartupConfig.cs` | PRESENT |", "Evidence should record generated value object.");
        RequireContains(evidence, "| `addons/game_framework/generated/config/Tables.cs` | PRESENT |", "Evidence should record generated table root.");
        RequireContains(evidence, "| `packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes` | PRESENT |", "Evidence should record generated binary data.");
        RequireContains(evidence, "COMMIT_ELIGIBLE", "Evidence should record that generated runtime bytes are not ignored by Git.");
        RequireContains(evidence, "`bash Luban/gen_client_bin.sh`", "Evidence should record the real generation command.");
        RequireContains(evidence, "S4-04", "Evidence should identify runtime bridge consumption as future S4-04 work.");
        RequireContains(evidence, "No `IConfigService`, GF-RESOURCE, Loading UI adapter, FairyGUI, or runtime table access service was implemented in Story 003.", "Evidence should keep runtime bridge out of Story 003.");
    }

    public static void GameFrameworkPanelExposesLubanGenerationWorkbench()
    {
        var plugin = ReadRepositoryFile("addons/game_framework_manager/plugin.gd");

        RequireContains(plugin, "const BUILD_EXPORT_TAB_NAME = \"Build Export Preflight\"", "Build/Export internal tab id should avoid NodePath separators.");
        RequireContains(plugin, "const LUBAN_TAB_NAME = \"Luban Config\"", "Luban internal tab id should avoid NodePath separators.");
        RequireContains(plugin, "{\"type\": \"group\", \"title\": \"Data Pipeline\"}", "Luban should live under Data Pipeline, not Add-ons.");
        RequireContains(plugin, "\"label\": \"Luban / Config\"", "Navigation should keep the user-facing Luban / Config label in English.");
        RejectContains(plugin, "const LUBAN_TAB_NAME = \"Luban / Config\"", "Internal tab names must not contain slash separators.");
        RejectContains(plugin, "const BUILD_EXPORT_TAB_NAME = \"Build/Export Preflight\"", "Internal tab names must not contain slash separators.");
        RequireContains(plugin, "\"Generate Tables\"", "Panel should expose the primary one-click conversion action.");
        RequireContains(plugin, "Luban/gen_client_bin.sh", "Panel should expose the macOS/Linux generation script.");
        RequireContains(plugin, "Luban\\\\gen_client_bin.bat", "Panel should expose the Windows generation script.");
        RequireContains(plugin, "_run_luban_generate", "Panel should route confirmed generation through a dedicated handler.");
        RequireContains(plugin, "_run_luban_print_paths", "Panel should support a non-mutating path dry run.");
        RequireContains(plugin, "_collect_project_files", "Panel should dynamically scan source and generated files.");
        RequireContains(plugin, "_luban_runtime_table_definitions", "Panel should compare generated outputs with runtime declarations.");
        RequireContains(plugin, "_luban_loader_table_definitions", "Panel should compare generated outputs with the runtime loader switch.");
        RequireContains(plugin, "Generated Only", "Panel should identify generated tables that are not wired to runtime.");
        RequireContains(plugin, "not wired to runtime", "Panel should avoid treating generated-only outputs as runtime-loaded tables.");
        RequireContains(plugin, "Runtime Loaded is not claimed by this panel", "Panel should not claim runtime ConfigService proof from file presence.");
    }

    public static void GameFrameworkPanelExposesBilingualLanguageSwitch()
    {
        var plugin = ReadRepositoryFile("addons/game_framework_manager/plugin.gd");

        RequireContains(plugin, "const PANEL_LANGUAGE_ZH = \"zh\"", "Panel should define a Chinese language mode.");
        RequireContains(plugin, "const PANEL_LANGUAGE_EN = \"en\"", "Panel should define an English language mode.");
        RequireContains(plugin, "var panel_language = PANEL_LANGUAGE_ZH", "Panel should default to Chinese for local readability.");
        RequireContains(plugin, "OptionButton.new()", "Panel should expose a visible language selector.");
        RequireContains(plugin, "language_selector.add_item(\"Chinese\")", "Language selector should expose Chinese mode without showing Chinese text on the control.");
        RequireContains(plugin, "language_selector.add_item(\"English\")", "Language selector should expose English mode.");
        RejectContains(plugin, "language_selector.add_item(\"中文\")", "Language selector control text should remain English-only.");
        RequireContains(plugin, "func _ui_text(english_text, chinese_text):", "Visible text should go through the bilingual helper.");
        RequireContains(plugin, "{\"type\": \"group\", \"title\": \"Framework Console\"}", "Left navigation group titles should remain English.");
        RequireContains(plugin, "{\"type\": \"group\", \"title\": \"Data Pipeline\"}", "Left navigation group titles should remain English.");
        RequireContains(plugin, "{\"type\": \"group\", \"title\": \"Add-ons\"}", "Left navigation group titles should remain English.");
        RequireContains(plugin, "{\"type\": \"group\", \"title\": \"Local Tools\"}", "Left navigation group titles should remain English.");
        RejectContains(plugin, "{\"type\": \"group\", \"title\": _ui_text(\"Framework Console\", \"Framework 控制台\")}", "Left navigation group titles should not switch to Chinese.");
        RejectContains(plugin, "{\"type\": \"group\", \"title\": _ui_text(\"Data Pipeline\", \"Data Pipeline 数据管线\")}", "Left navigation group titles should not switch to Chinese.");
        RejectContains(plugin, "{\"type\": \"group\", \"title\": _ui_text(\"Add-ons\", \"Add-ons 插件\")}", "Left navigation group titles should not switch to Chinese.");
        RejectContains(plugin, "{\"type\": \"group\", \"title\": _ui_text(\"Local Tools\", \"Local Tools 本机工具\")}", "Left navigation group titles should not switch to Chinese.");
        RequireContains(plugin, "\"label\": \"Dashboard\"", "Left navigation button labels should remain English.");
        RequireContains(plugin, "\"label\": \"Core Validation\"", "Left navigation button labels should remain English.");
        RequireContains(plugin, "\"label\": \"Luban / Config\"", "Left navigation button labels should remain English.");
        RejectContains(plugin, "\"label\": _ui_text(\"Dashboard\", \"Dashboard 总览\")", "Left navigation button labels should not switch to Chinese.");
        RejectContains(plugin, "\"label\": _ui_text(\"Core Validation\", \"Core Validation 核心验证\")", "Left navigation button labels should not switch to Chinese.");
        RejectContains(plugin, "\"label\": _ui_text(\"Luban / Config\", \"Luban / Config 转表配置\")", "Left navigation button labels should not switch to Chinese.");
        RequireContains(plugin, "_ui_text(\"Framework Dashboard\", \"Framework Dashboard 总览\")", "Dashboard content should still support Chinese mode.");
        RequireContains(plugin, "_ui_text(\"Core Validation\", \"Core Validation 核心验证\")", "Core Validation content should still support Chinese mode.");
        RequireContains(plugin, "_ui_text(\"Luban / Config Workbench\", \"Luban / Config 转表工作台\")", "Luban content should still support Chinese mode.");
        RequireContains(plugin, "generate.text = \"Generate Tables\"", "Primary Luban action button should remain English-only.");
        RequireContains(plugin, "run.text = \"Run Core Validation\"", "Core Validation action button should remain English-only.");
        RequireContains(plugin, "run.text = \"Run Linux Preflight\"", "Build preflight action button should remain English-only.");
        RequireContains(plugin, "refresh_button.text = \"Refresh\"", "Header Refresh button should remain English-only.");
        RejectContains(plugin, ".text = _ui_text(\"Generate Tables\", \"一键转表 Generate Tables\")", "Button text should not switch to Chinese.");
        RejectContains(plugin, ".text = _ui_text(\"Run Core Validation\", \"运行 Core Validation\")", "Button text should not switch to Chinese.");
        RejectContains(plugin, ".text = _ui_text(\"Refresh\", \"刷新 Refresh\")", "Button text should not switch to Chinese.");
        RequireContains(plugin, "_ui_text(\"Build / Export\", \"Build / Export 构建导出\")", "Build/Export should keep the English proper noun in Chinese mode.");
        RequireContains(plugin, "Generated Only", "Status vocabulary should remain stable for diagnostic evidence.");
        RequireContains(plugin, "Raw CLI Output", "Raw command output should remain available without translation loss.");
    }

    public static void GameFrameworkDashboardAvoidsHorizontalOverflowSources()
    {
        var plugin = ReadRepositoryFile("addons/game_framework_manager/plugin.gd");

        RequireContains(plugin, "func _create_dashboard_status_grid(snapshot):", "Dashboard should expose a dedicated status grid builder.");
        RequireContains(plugin, "grid.columns = 2", "Dashboard status grid should avoid the previous three-column minimum width.");
        RequireContains(plugin, "func _create_dashboard_status_tile(title, value, detail, kind, minimum_width = 260):", "Status tiles should support per-call minimum width overrides.");
        RequireContains(plugin, "str(snapshot.get(\"core_kind\", \"info\")),\n\t\t0", "Dashboard tiles should opt out of the shared 260px minimum width.");
        RequireContains(plugin, "var actions = HFlowContainer.new()", "Dashboard quick actions should wrap instead of forcing a horizontal row.");
        RequireContains(plugin, "actions.size_flags_horizontal = Control.SIZE_EXPAND_FILL", "Dashboard quick actions should fit the available panel width.");
        RejectContains(plugin, "func _create_dashboard_status_grid(snapshot):\n\tvar grid = GridContainer.new()\n\tgrid.columns = 3", "Dashboard should not use the old three-column layout.");
    }

    private static Luban.ByteBuf LoadGeneratedByteBuf(string file)
    {
        var root = TestRepository.FindRepositoryRoot();
        var packageOwned = file.StartsWith("projectdefault_", StringComparison.Ordinal) ||
                           file.StartsWith("l10n_", StringComparison.Ordinal);
        var path = packageOwned
            ? Path.Combine(root, "packages", "project_default", "payload", "generated", "config", "bin", file + ".bytes")
            : Path.Combine(root, "addons", "game_framework", "generated", "config", "bin", file + ".bytes");
        TestAssert.True(File.Exists(path), "Generated Luban bytes should exist: " + file);
        return new Luban.ByteBuf(File.ReadAllBytes(path));
    }

    private static void AssertGeneratedFile(string root, string relativePath)
    {
        var fullPath = Path.Combine(root, ToSystemPath(relativePath));
        TestAssert.True(File.Exists(fullPath), "Generated artifact should exist: " + relativePath);
        TestAssert.True(new FileInfo(fullPath).Length > 0, "Generated artifact should not be empty: " + relativePath);
    }

    private static int RunGitCheckIgnore(string root, string relativePath)
    {
        using var process = new Process();
        process.StartInfo.FileName = "git";
        process.StartInfo.WorkingDirectory = root;
        process.StartInfo.RedirectStandardError = true;
        process.StartInfo.ArgumentList.Add("check-ignore");
        process.StartInfo.ArgumentList.Add("--quiet");
        process.StartInfo.ArgumentList.Add("--");
        process.StartInfo.ArgumentList.Add(relativePath);
        process.Start();
        process.WaitForExit();

        TestAssert.True(process.ExitCode is 0 or 1, "git check-ignore should complete for: " + relativePath + " stderr=" + process.StandardError.ReadToEnd());
        return process.ExitCode;
    }

    private static string ReadXlsxText(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, ToSystemPath(relativePath));
        TestAssert.True(File.Exists(path), "Expected workbook to exist: " + relativePath);

        using var archive = ZipFile.OpenRead(path);
        var xmlTexts = archive.Entries
            .Where(entry => entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .Select(entry =>
            {
                using var stream = entry.Open();
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            });

        return string.Join("\n", xmlTexts);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, ToSystemPath(relativePath));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static byte[] ReadRepositoryBytes(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, ToSystemPath(relativePath));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllBytes(path);
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string forbidden, string message)
    {
        TestAssert.True(!value.Contains(forbidden, StringComparison.Ordinal), message);
    }

    private static void RejectBytesContain(byte[] value, string forbidden, string message)
    {
        var token = forbidden.Select(static c => (byte)c).ToArray();
        for (var i = 0; i <= value.Length - token.Length; i++)
        {
            var matched = true;
            for (var j = 0; j < token.Length; j++)
            {
                if (value[i + j] != token[j])
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                TestAssert.True(false, message);
            }
        }
    }
}
