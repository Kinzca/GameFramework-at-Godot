using System.Text.RegularExpressions;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# validation rules for scene keys and local scene catalog paths.
/// </summary>
public static partial class SceneKeyValidation
{
    /// <summary>Stable code for empty scene-key input.</summary>
    public const string EmptySceneKeyCode = "gf.scene.key.empty";

    /// <summary>Stable code for malformed scene-key input.</summary>
    public const string MalformedSceneKeyCode = "gf.scene.key.malformed";

    /// <summary>Stable code for unknown scene-key input.</summary>
    public const string UnknownSceneKeyCode = "gf.scene.key.unknown";

    /// <summary>Stable code for duplicate scene-key definitions.</summary>
    public const string DuplicateSceneKeyCode = "gf.scene.key.duplicate";

    /// <summary>Stable code for empty scene-path input.</summary>
    public const string EmptyScenePathCode = "gf.scene.path.empty";

    /// <summary>Stable code for remote URL-like scene paths.</summary>
    public const string RemoteScenePathCode = "gf.scene.path.remote_url";

    /// <summary>Stable code for absolute filesystem scene paths.</summary>
    public const string AbsoluteScenePathCode = "gf.scene.path.absolute";

    /// <summary>Stable code for parent-directory escape scene paths.</summary>
    public const string ParentEscapeScenePathCode = "gf.scene.path.parent_escape";

    /// <summary>Stable code for user-patch scene paths.</summary>
    public const string UserPatchScenePathCode = "gf.scene.path.user_patch";

    /// <summary>Stable code for non-res local scene paths.</summary>
    public const string NonResScenePathCode = "gf.scene.path.non_res";

    /// <summary>Validates and normalizes a stable scene key.</summary>
    public static SceneKeyValidationResult ValidateSceneKey(string? sceneKey)
    {
        if (string.IsNullOrWhiteSpace(sceneKey))
        {
            return SceneKeyValidationResult.Failure(CreateKeyDiagnostic(
                EmptySceneKeyCode,
                "Scene key is required.",
                sceneKey,
                "Provide a non-empty stable scene key such as scene.default.loading."));
        }

        var normalized = sceneKey.Trim();
        if (!SceneKeyPattern().IsMatch(normalized))
        {
            var safeValue = IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
            return SceneKeyValidationResult.Failure(CreateKeyDiagnostic(
                MalformedSceneKeyCode,
                $"Scene key is malformed: {safeValue}",
                normalized,
                "Use lowercase dot-separated segments containing letters, numbers, and underscores."));
        }

        return SceneKeyValidationResult.Success(normalized);
    }

    /// <summary>Validates and normalizes a local catalog-owned scene resource path.</summary>
    public static SceneKeyValidationResult ValidateLocalScenePath(string? path, string? sceneKey = null)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                EmptyScenePathCode,
                "Scene path is required.",
                sceneKey,
                path,
                "Provide a local res:// scene path owned by the catalog."));
        }

        var normalized = path.Trim();
        if (IsRemoteUrlLike(normalized))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                RemoteScenePathCode,
                "Remote URL-like scene paths are not valid local catalog entries.",
                sceneKey,
                normalized,
                "Keep remote resource resolution in future resource-version stories, not in this local resolver."));
        }

        if (IsUserPatchPath(normalized))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                UserPatchScenePathCode,
                "user:// patch paths are not valid local catalog entries.",
                sceneKey,
                normalized,
                "Validate and activate patch paths through the future patch catalog boundary."));
        }

        if (IsAbsolutePath(normalized))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                AbsoluteScenePathCode,
                "Absolute filesystem paths are not valid local scene catalog entries.",
                sceneKey,
                normalized,
                "Use a project-local res:// scene path."));
        }

        if (ContainsParentDirectoryEscape(normalized))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                ParentEscapeScenePathCode,
                "Scene paths cannot contain parent-directory escape segments.",
                sceneKey,
                normalized,
                "Use a normalized res:// path that stays inside the project resource tree."));
        }

        if (!normalized.StartsWith("res://", StringComparison.Ordinal))
        {
            return SceneKeyValidationResult.Failure(CreatePathDiagnostic(
                NonResScenePathCode,
                "Scene catalog paths must use local res:// resources.",
                sceneKey,
                normalized,
                "Move this entry to a local res:// scene path or defer it to the correct adapter boundary."));
        }

        return SceneKeyValidationResult.Success(normalized);
    }

    /// <summary>Creates a diagnostic for a validly shaped but unknown scene key.</summary>
    public static SceneKeyValidationDiagnostic CreateUnknownSceneKeyDiagnostic(string sceneKey)
    {
        var normalized = string.IsNullOrWhiteSpace(sceneKey) ? string.Empty : sceneKey.Trim();
        return CreateKeyDiagnostic(
            UnknownSceneKeyCode,
            $"Scene key was not found in the local scene catalog: {normalized}",
            normalized,
            "Register the scene key in the local catalog or request a known key.");
    }

    /// <summary>Creates a diagnostic for duplicate scene-key definitions.</summary>
    public static SceneKeyValidationDiagnostic CreateDuplicateSceneKeyDiagnostic(string sceneKey)
    {
        return CreateKeyDiagnostic(
            DuplicateSceneKeyCode,
            $"Duplicate scene key is not allowed: {sceneKey}",
            sceneKey,
            "Remove the duplicate entry or assign a unique stable scene key.");
    }

    /// <summary>Returns whether a value is unsafe to echo in diagnostic context.</summary>
    public static bool IsUnsafeDiagnosticContext(string value)
    {
        return IsRemoteUrlLike(value) ||
            IsUserPatchPath(value) ||
            IsAbsolutePath(value) ||
            ContainsParentDirectoryEscape(value);
    }

    internal static SceneKeyValidationDiagnostic CreateEntryDiagnostic(
        string code,
        string message,
        string? sceneKey,
        string actionDescription)
    {
        return CreateKeyDiagnostic(code, message, sceneKey, actionDescription);
    }

    private static SceneKeyValidationDiagnostic CreateKeyDiagnostic(
        string code,
        string message,
        string? sceneKey,
        string actionDescription)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(sceneKey))
        {
            context["scene_key"] = sceneKey.Trim();
        }

        return new SceneKeyValidationDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Warning,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction("Fix scene catalog entry", actionDescription),
            context);
    }

    private static SceneKeyValidationDiagnostic CreatePathDiagnostic(
        string code,
        string message,
        string? sceneKey,
        string? path,
        string actionDescription)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(sceneKey))
        {
            context["scene_key"] = sceneKey.Trim();
        }

        if (!string.IsNullOrWhiteSpace(path))
        {
            context["path"] = path.Trim();
        }

        return new SceneKeyValidationDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Error,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction("Fix scene catalog path", actionDescription),
            context);
    }

    private static bool IsRemoteUrlLike(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUserPatchPath(string value)
    {
        return value.StartsWith("user://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAbsolutePath(string value)
    {
        return value.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/", StringComparison.Ordinal) ||
            WindowsAbsolutePathPattern().IsMatch(value);
    }

    private static bool ContainsParentDirectoryEscape(string value)
    {
        return value.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment == "..");
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex SceneKeyPattern();

    [GeneratedRegex(@"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsAbsolutePathPattern();
}
