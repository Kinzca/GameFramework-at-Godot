using GameFrameworkManager.Core.Services;

internal static class GameFrameworkRootAutoloadTests
{
    public static void CoreAutoloadRegistrationCreatesSingleEnabledRoot()
    {
        using var project = CreateProject("""
; Engine configuration file.
config_version=5

[application]

config/name="Test"
""");

        var service = new CoreAutoloadService();
        var changed = service.EnsureProjectAutoload(project.Root);
        var text = File.ReadAllText(Path.Combine(project.Root, "project.godot"));
        var messages = service.ValidateProject(project.Root);

        TestAssert.True(changed, "Core Autoload registration should update missing project settings.");
        TestAssert.Equal(1, CountOccurrences(text, "GameFrameworkRoot="));
        TestAssert.True(text.Contains("GameFrameworkRoot=\"*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs\"", StringComparison.Ordinal), "Core Autoload should be enabled at the approved script path.");
        TestAssert.True(!messages.Any(message => message.Severity == "Error"), "Valid Core Autoload should not produce errors.");
    }

    public static void CoreAutoloadValidationReportsMissingRoot()
    {
        using var project = CreateProject("""
config_version=5

[autoload]

InputHelper="*uid://input"
""");

        var messages = new CoreAutoloadService().ValidateProject(project.Root);

        AssertContainsMessage(messages, "gf.boot.missing_autoload");
    }

    public static void CoreAutoloadValidationReportsDuplicateDisabledAndWrongPathRoots()
    {
        using var duplicate = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
GameFrameworkRoot="*res://addons/project_default/GameFrameworkRoot.cs"
""");

        using var disabled = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
""");

        using var wrongPath = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="*res://addons/project_default/GameFrameworkRoot.cs"
""");

        var service = new CoreAutoloadService();

        AssertContainsMessage(service.ValidateProject(duplicate.Root), "gf.boot.duplicate_autoload");
        AssertContainsMessage(service.ValidateProject(disabled.Root), "gf.boot.disabled_autoload");
        AssertContainsMessage(service.ValidateProject(wrongPath.Root), "gf.boot.wrong_autoload_path");
    }

    public static void CoreAutoloadValidationReportsInvalidScriptStates()
    {
        using var missingScript = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
""", writeScript: false);

        using var nonNodeScript = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
""", scriptSource: """
namespace GameFrameworkAtGodot.Core;

public sealed class GameFrameworkRoot
{
}
""");

        var service = new CoreAutoloadService();

        AssertContainsMessage(service.ValidateProject(missingScript.Root), "gf.boot.autoload_script_missing");
        AssertContainsMessage(service.ValidateProject(nonNodeScript.Root), "gf.boot.autoload_script_not_node");
    }

    public static void CoreAutoloadRegistrationSkipsWritesWhenScriptPreflightFails()
    {
        using var project = CreateProject("""
config_version=5

[application]

config/name="Test"
""", writeScript: false);

        var projectSettingsPath = Path.Combine(project.Root, "project.godot");
        var before = File.ReadAllText(projectSettingsPath);

        AssertThrows<InvalidDataException>(() => new CoreAutoloadService().EnsureProjectAutoload(project.Root));

        var after = File.ReadAllText(projectSettingsPath);
        TestAssert.Equal(before, after);
    }

    public static void CoreAutoloadValidationDoesNotRequireDefaultPackageAutoloads()
    {
        using var project = CreateProject("""
config_version=5

[autoload]

GameFrameworkRoot="*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
""");

        var messages = new CoreAutoloadService().ValidateProject(project.Root);
        var joined = string.Join(Environment.NewLine, messages.Select(message => message.Message));

        TestAssert.True(!messages.Any(message => message.Severity == "Error"), "Core Autoload validation should pass without default package Autoloads.");
        TestAssert.True(!joined.Contains("InputHelper", StringComparison.Ordinal), "Core Autoload validation must not require InputHelper.");
        TestAssert.True(!joined.Contains("Phantom", StringComparison.Ordinal), "Core Autoload validation must not require camera adapters.");
        TestAssert.True(!joined.Contains("FairyGUI", StringComparison.Ordinal), "Core Autoload validation must not require default UI adapters.");
        TestAssert.True(!joined.Contains("SoundManager", StringComparison.Ordinal), "Core Autoload validation must not require default audio adapters.");
    }

    public static void CoreAutoloadRegistrationPreservesOptionalPluginAutoloads()
    {
        using var project = CreateProject("""
config_version=5

[autoload]

InputHelper="*uid://input"
PhantomCameraManager="*uid://camera"
GameFrameworkRoot="res://addons/project_default/GameFrameworkRoot.cs"
""");

        var service = new CoreAutoloadService();
        service.EnsureProjectAutoload(project.Root);
        var text = File.ReadAllText(Path.Combine(project.Root, "project.godot"));
        var messages = service.ValidateProject(project.Root);

        TestAssert.Equal(1, CountOccurrences(text, "GameFrameworkRoot="));
        TestAssert.True(text.Contains("InputHelper=\"*uid://input\"", StringComparison.Ordinal), "Existing optional InputHelper Autoload should be preserved.");
        TestAssert.True(text.Contains("PhantomCameraManager=\"*uid://camera\"", StringComparison.Ordinal), "Existing optional camera Autoload should be preserved.");
        TestAssert.True(!messages.Any(message => message.Severity == "Error"), "Ensured Core Autoload should validate.");
    }

    private static TempProject CreateProject(string projectSettingsText, bool writeScript = true, string? scriptSource = null)
    {
        var project = new TempProject();
        File.WriteAllText(Path.Combine(project.Root, "project.godot"), projectSettingsText);

        var scriptPath = Path.Combine(project.Root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs");
        if (writeScript)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);
            File.WriteAllText(scriptPath, scriptSource ?? """
using Godot;

namespace GameFrameworkAtGodot.Core;

public partial class GameFrameworkRoot : Node
{
}
""");
        }

        return project;
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static void AssertContainsMessage(IEnumerable<GameFrameworkManager.Core.Models.ValidationMessage> messages, string id)
    {
        TestAssert.True(messages.Any(message => message.Id == id), $"Expected validation message {id}.");
    }

    private static void AssertThrows<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new Exception($"Expected exception {typeof(TException).Name}.");
    }
}
