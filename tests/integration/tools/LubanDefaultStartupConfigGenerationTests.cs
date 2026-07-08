using System.Diagnostics;
using System.IO.Compression;

internal static class LubanDefaultStartupConfigGenerationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md";
    private const string SourceRelativePath = "Luban/Config/Datas/ProjectDefault/default_startup_config.xlsx";
    private const string TablesRelativePath = "Luban/Config/Datas/__tables__.xlsx";
    private const string GeneratedCodeRelativePath = "addons/game_framework/generated/config/ProjectDefault/DefaultStartupConfig.cs";
    private const string GeneratedTableRelativePath = "addons/game_framework/generated/config/ProjectDefault/StartupConfig.cs";
    private const string GeneratedBytesRelativePath = "addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes";

    private static readonly string[] GeneratedRuntimeCodeRelativePaths =
    [
        "addons/game_framework/generated/config/Tables.cs",
        "addons/game_framework/generated/config/Common/Config.cs",
        "addons/game_framework/generated/config/Common/GameConfig.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityActorInfo.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityActorInfoConfig.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityBaseInfo.cs",
        "addons/game_framework/generated/config/EntityConfig/EntityBaseInfoConfig.cs",
        "addons/game_framework/generated/config/L10N/LocalizeConfig.cs",
        "addons/game_framework/generated/config/L10N/LocalizeConfig_CN.cs",
        "addons/game_framework/generated/config/L10N/LocalizeConfig_EN.cs",
        "addons/game_framework/generated/config/L10N/LocalizeConfig_TW.cs",
        "addons/game_framework/generated/config/L10N/LocalizeConfig_JP.cs",
        "addons/game_framework/generated/config/L10N/Localize_CN.cs",
        "addons/game_framework/generated/config/L10N/Localize_EN.cs",
        "addons/game_framework/generated/config/L10N/Localize_TW.cs",
        "addons/game_framework/generated/config/L10N/Localize_JP.cs",
        "addons/game_framework/generated/config/Music/MusicItem.cs",
        "addons/game_framework/generated/config/Music/TbMusicItem.cs",
        "addons/game_framework/generated/config/ProjectDefault/DefaultStartupConfig.cs",
        "addons/game_framework/generated/config/ProjectDefault/StartupConfig.cs",
        "addons/game_framework/generated/config/vector2.cs",
        "addons/game_framework/generated/config/vector3.cs",
        "addons/game_framework/generated/config/vector4.cs"
    ];

    private static readonly string[] GeneratedRuntimeBytesRelativePaths =
    [
        "addons/game_framework/generated/config/bin/common_config.bytes",
        "addons/game_framework/generated/config/bin/entityconfig_entityactorinfo.bytes",
        "addons/game_framework/generated/config/bin/entityconfig_entitybaseinfo.bytes",
        "addons/game_framework/generated/config/bin/l10n_localize_cn.bytes",
        "addons/game_framework/generated/config/bin/l10n_localize_en.bytes",
        "addons/game_framework/generated/config/bin/l10n_localize_tw.bytes",
        "addons/game_framework/generated/config/bin/l10n_localize_jp.bytes",
        "addons/game_framework/generated/config/bin/music_tbmusicitem.bytes",
        "addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes"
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
        RequireContains(evidence, "| `addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes` | PRESENT |", "Evidence should record generated binary data.");
        RequireContains(evidence, "COMMIT_ELIGIBLE", "Evidence should record that generated runtime bytes are not ignored by Git.");
        RequireContains(evidence, "`bash Luban/gen_client_bin.sh`", "Evidence should record the real generation command.");
        RequireContains(evidence, "S4-04", "Evidence should identify runtime bridge consumption as future S4-04 work.");
        RequireContains(evidence, "No `IConfigService`, GF-RESOURCE, Loading UI adapter, FairyGUI, or runtime table access service was implemented in Story 003.", "Evidence should keep runtime bridge out of Story 003.");
    }

    private static Luban.ByteBuf LoadGeneratedByteBuf(string file)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "addons", "game_framework", "generated", "config", "bin", file + ".bytes");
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
