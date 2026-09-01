using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Installs and validates the mandatory GameFramework runtime Autoload entry.
/// </summary>
public sealed class CoreAutoloadService
{
    /// <summary>The single mandatory Core Autoload name.</summary>
    public const string AutoloadName = "GameFrameworkRoot";

    /// <summary>The approved Core script path for the mandatory Autoload.</summary>
    public const string AutoloadPath = "res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs";

    private const string ProjectSettingsFileName = "project.godot";
    private const string AutoloadSection = "autoload";
    private const string EnabledPrefix = "*";

    /// <summary>Ensures project.godot contains exactly one enabled GameFrameworkRoot Autoload entry.</summary>
    public bool EnsureProjectAutoload(string projectRoot)
    {
        var projectSettingsPath = Path.Combine(projectRoot, ProjectSettingsFileName);
        if (!File.Exists(projectSettingsPath))
        {
            throw new FileNotFoundException("Godot project settings were not found.", projectSettingsPath);
        }

        var scriptMessages = ValidateAutoloadScript(projectRoot);
        if (scriptMessages.Any(message => message.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidDataException(string.Join(
                Environment.NewLine,
                scriptMessages.Select(message => $"{message.Severity}: {message.Id} - {message.Message}")));
        }

        var current = File.ReadAllText(projectSettingsPath);
        var next = EnsureProjectAutoloadText(current);
        if (string.Equals(current, next, StringComparison.Ordinal))
        {
            return false;
        }

        File.WriteAllText(projectSettingsPath, next);
        return true;
    }

    /// <summary>Returns project.godot text with one enabled GameFrameworkRoot Autoload entry.</summary>
    public string EnsureProjectAutoloadText(string projectSettingsText)
    {
        var newline = DetectNewline(projectSettingsText);
        var endsWithNewline = projectSettingsText.EndsWith("\n", StringComparison.Ordinal);
        var lines = NormalizeNewlines(projectSettingsText).Split('\n').ToList();
        if (endsWithNewline && lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        if (lines.Count == 1 && lines[0].Length == 0)
        {
            lines.Clear();
        }

        var autoloadHeaderIndex = FindSectionHeader(lines, AutoloadSection);
        if (autoloadHeaderIndex < 0)
        {
            if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1]))
            {
                lines.Add("");
            }

            lines.Add("[autoload]");
            lines.Add("");
            lines.Add(EnabledAutoloadLine());
            return JoinLines(lines, newline, endsWithNewline: true);
        }

        RemoveAutoloadEntries(lines, autoloadHeaderIndex, AutoloadName);
        var insertIndex = autoloadHeaderIndex + 1;
        if (insertIndex < lines.Count && string.IsNullOrWhiteSpace(lines[insertIndex]))
        {
            insertIndex++;
        }

        lines.Insert(insertIndex, EnabledAutoloadLine());
        return JoinLines(lines, newline, endsWithNewline);
    }

    /// <summary>Validates the current project Autoload settings for the mandatory Core root.</summary>
    public IReadOnlyList<ValidationMessage> ValidateProject(string projectRoot)
    {
        var projectSettingsPath = Path.Combine(projectRoot, ProjectSettingsFileName);
        if (!File.Exists(projectSettingsPath))
        {
            return
            [
                Error(
                    "gf.boot.project_settings_missing",
                    "GF-BOOT: project.godot was not found. Action: open a Godot project root or create project settings before validating Core Autoload.")
            ];
        }

        return ValidateProjectText(File.ReadAllText(projectSettingsPath), projectRoot);
    }

    /// <summary>Validates project.godot text for the mandatory Core root.</summary>
    public IReadOnlyList<ValidationMessage> ValidateProjectText(string projectSettingsText, string? projectRoot = null)
    {
        var messages = new List<ValidationMessage>();
        var entries = ParseAutoloadEntries(projectSettingsText);
        var roots = entries
            .Where(entry => entry.Name.Equals(AutoloadName, StringComparison.Ordinal))
            .ToList();

        if (roots.Count == 0)
        {
            messages.Add(Error(
                "gf.boot.missing_autoload",
                $"GF-BOOT: Missing {AutoloadName} Autoload. Expected enabled entry {EnabledAutoloadLine()}. Action: run Core install/validate to register the mandatory Core root."));
            return messages;
        }

        if (roots.Count > 1)
        {
            messages.Add(Error(
                "gf.boot.duplicate_autoload",
                $"GF-BOOT: Found {roots.Count} {AutoloadName} Autoload entries. Action: keep exactly one enabled entry pointing to {AutoloadPath}."));
        }

        foreach (var root in roots)
        {
            if (!root.Enabled)
            {
                messages.Add(Error(
                    "gf.boot.disabled_autoload",
                    $"GF-BOOT: {AutoloadName} Autoload is disabled at line {root.LineNumber}. Observed path: {root.Path}. Action: enable it as {EnabledAutoloadLine()}."));
            }

            if (!root.Path.Equals(AutoloadPath, StringComparison.Ordinal))
            {
                messages.Add(Error(
                    "gf.boot.wrong_autoload_path",
                    $"GF-BOOT: {AutoloadName} Autoload points to {root.Path} at line {root.LineNumber}. Expected {AutoloadPath}. Action: update the Autoload path."));
            }
        }

        if (projectRoot is not null)
        {
            ValidateScriptPath(projectRoot, messages);
        }

        return messages;
    }

    /// <summary>Validates that the approved Core Autoload script exists and inherits Godot.Node.</summary>
    public IReadOnlyList<ValidationMessage> ValidateAutoloadScript(string projectRoot)
    {
        var messages = new List<ValidationMessage>();
        ValidateScriptPath(projectRoot, messages);
        return messages;
    }

    private static void ValidateScriptPath(string projectRoot, List<ValidationMessage> messages)
    {
        var relativePath = AutoloadPath["res://".Length..].Replace('/', Path.DirectorySeparatorChar);
        var scriptPath = PathSafety.ResolveInside(projectRoot, relativePath);
        if (!File.Exists(scriptPath))
        {
            messages.Add(Error(
                "gf.boot.autoload_script_missing",
                $"GF-BOOT: {AutoloadName} script is missing at {AutoloadPath}. Action: restore the Godot runtime adapter before registering the Autoload."));
            return;
        }

        var source = File.ReadAllText(scriptPath);
        if (!source.Contains("partial class GameFrameworkRoot : Node", StringComparison.Ordinal) &&
            !source.Contains("partial class GameFrameworkRoot : Godot.Node", StringComparison.Ordinal))
        {
            messages.Add(Error(
                "gf.boot.autoload_script_not_node",
                $"GF-BOOT: {AutoloadName} script does not declare a partial Godot Node class. Action: ensure the Godot runtime script inherits Godot.Node."));
        }
    }

    private static List<AutoloadEntry> ParseAutoloadEntries(string projectSettingsText)
    {
        var entries = new List<AutoloadEntry>();
        var inAutoload = false;
        var lines = NormalizeNewlines(projectSettingsText).Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                inAutoload = trimmed[1..^1].Equals(AutoloadSection, StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inAutoload || trimmed.Length == 0 || trimmed.StartsWith(";", StringComparison.Ordinal))
            {
                continue;
            }

            var separator = trimmed.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var name = trimmed[..separator].Trim();
            var rawValue = Unquote(trimmed[(separator + 1)..].Trim());
            var enabled = rawValue.StartsWith(EnabledPrefix, StringComparison.Ordinal);
            var path = enabled ? rawValue[EnabledPrefix.Length..] : rawValue;
            entries.Add(new AutoloadEntry(name, path, enabled, i + 1));
        }

        return entries;
    }

    private static int FindSectionHeader(IReadOnlyList<string> lines, string sectionName)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) &&
                trimmed.EndsWith("]", StringComparison.Ordinal) &&
                trimmed[1..^1].Equals(sectionName, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static void RemoveAutoloadEntries(List<string> lines, int autoloadHeaderIndex, string autoloadName)
    {
        var index = autoloadHeaderIndex + 1;
        while (index < lines.Count)
        {
            var trimmed = lines[index].Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                return;
            }

            var separator = trimmed.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && trimmed[..separator].Trim().Equals(autoloadName, StringComparison.Ordinal))
            {
                lines.RemoveAt(index);
                continue;
            }

            index++;
        }
    }

    private static ValidationMessage Error(string id, string message)
    {
        return new ValidationMessage("Error", id, message);
    }

    private static string EnabledAutoloadLine()
    {
        return $"{AutoloadName}=\"{EnabledPrefix}{AutoloadPath}\"";
    }

    private static string Unquote(string value)
    {
        return value.Length >= 2 && value[0] == '"' && value[^1] == '"'
            ? value[1..^1]
            : value;
    }

    private static string NormalizeNewlines(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static string DetectNewline(string text)
    {
        return text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    }

    private static string JoinLines(IEnumerable<string> lines, string newline, bool endsWithNewline)
    {
        var text = string.Join(newline, lines);
        return endsWithNewline ? text + newline : text;
    }

    private sealed record AutoloadEntry(string Name, string Path, bool Enabled, int LineNumber);
}
