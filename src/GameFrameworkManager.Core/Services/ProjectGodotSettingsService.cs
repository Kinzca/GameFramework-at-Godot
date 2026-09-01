namespace GameFrameworkManager.Core.Services;

/// <summary>Applies package-owned boolean settings without rewriting unrelated project.godot content.</summary>
public static class ProjectGodotSettingsService
{
    public static void Apply(string projectRoot, IReadOnlyDictionary<string, bool> settings)
    {
        if (settings.Count == 0)
        {
            return;
        }

        var projectPath = ResolveProjectPath(projectRoot);
        var current = File.ReadAllText(projectPath);
        var next = ApplyText(current, settings);
        if (current.Equals(next, StringComparison.Ordinal))
        {
            return;
        }

        var tempPath = projectPath + ".gfg_tmp";
        File.WriteAllText(tempPath, next);
        File.Move(tempPath, projectPath, overwrite: true);
    }

    public static string Capture(string projectRoot)
    {
        return File.ReadAllText(ResolveProjectPath(projectRoot));
    }

    public static void Restore(string projectRoot, string snapshot)
    {
        var projectPath = ResolveProjectPath(projectRoot);
        var tempPath = projectPath + ".gfg_restore_tmp";
        File.WriteAllText(tempPath, snapshot);
        File.Move(tempPath, projectPath, overwrite: true);
    }

    public static bool TryReadBool(string projectRoot, string qualifiedKey, out bool value)
    {
        value = false;
        var projectPath = Path.Combine(projectRoot, "project.godot");
        return File.Exists(projectPath) && TryReadBoolText(File.ReadAllText(projectPath), qualifiedKey, out value);
    }

    public static string ApplyText(string projectSettingsText, IReadOnlyDictionary<string, bool> settings)
    {
        var newline = projectSettingsText.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var endsWithNewline = projectSettingsText.EndsWith("\n", StringComparison.Ordinal);
        var normalized = projectSettingsText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n').ToList();
        if (endsWithNewline && lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        foreach (var (qualifiedKey, settingValue) in settings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            ApplySetting(lines, qualifiedKey, settingValue);
        }

        var result = string.Join(newline, lines);
        return endsWithNewline ? result + newline : result;
    }

    public static bool TryReadBoolText(string projectSettingsText, string qualifiedKey, out bool value)
    {
        value = false;
        var (section, key) = SplitQualifiedKey(qualifiedKey);
        var inSection = false;
        foreach (var line in projectSettingsText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                inSection = trimmed[1..^1].Equals(section, StringComparison.Ordinal);
                continue;
            }

            if (!inSection || !trimmed.StartsWith(key + "=", StringComparison.Ordinal))
            {
                continue;
            }

            return bool.TryParse(trimmed[(key.Length + 1)..].Trim(), out value);
        }

        return false;
    }

    private static string ResolveProjectPath(string projectRoot)
    {
        var projectPath = Path.Combine(projectRoot, "project.godot");
        if (!File.Exists(projectPath))
        {
            throw new FileNotFoundException("project.godot was not found.", projectPath);
        }

        return projectPath;
    }

    private static void ApplySetting(List<string> lines, string qualifiedKey, bool value)
    {
        var (section, key) = SplitQualifiedKey(qualifiedKey);
        var sectionHeader = "[" + section + "]";
        var sectionIndex = lines.FindIndex(line => line.Trim().Equals(sectionHeader, StringComparison.Ordinal));
        if (sectionIndex < 0)
        {
            if (lines.Count > 0 && lines[^1].Length != 0)
            {
                lines.Add(string.Empty);
            }

            lines.Add(sectionHeader);
            lines.Add(string.Empty);
            lines.Add(key + "=" + value.ToString().ToLowerInvariant());
            return;
        }

        var nextSection = lines.FindIndex(sectionIndex + 1, line =>
            line.TrimStart().StartsWith("[", StringComparison.Ordinal) &&
            line.TrimEnd().EndsWith("]", StringComparison.Ordinal));
        if (nextSection < 0)
        {
            nextSection = lines.Count;
        }

        for (var index = sectionIndex + 1; index < nextSection; index++)
        {
            var trimmed = lines[index].TrimStart();
            if (trimmed.StartsWith(key + "=", StringComparison.Ordinal))
            {
                lines[index] = key + "=" + value.ToString().ToLowerInvariant();
                return;
            }
        }

        lines.Insert(nextSection, key + "=" + value.ToString().ToLowerInvariant());
    }

    private static (string Section, string Key) SplitQualifiedKey(string qualifiedKey)
    {
        var separator = qualifiedKey.LastIndexOf('/');
        if (separator <= 0 || separator == qualifiedKey.Length - 1)
        {
            throw new InvalidDataException("Project setting must use section/key form: " + qualifiedKey);
        }

        return (qualifiedKey[..separator], qualifiedKey[(separator + 1)..]);
    }
}
