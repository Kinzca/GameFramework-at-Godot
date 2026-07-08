using System.Collections;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# validation rules for settings keys and plain JSON-style values.
/// </summary>
public static partial class SettingsValidation
{
    /// <summary>Stable code for empty settings-key input.</summary>
    public const string EmptyKeyCode = "gf.settings.key.empty";

    /// <summary>Stable code for malformed settings-key input.</summary>
    public const string MalformedKeyCode = "gf.settings.key.malformed";

    /// <summary>Stable code for raw path, resource, URL, or boundary-specific settings keys.</summary>
    public const string ForbiddenKeyReferenceCode = "gf.settings.key.forbidden_reference";

    /// <summary>Stable code for Project Default implementation detail keys.</summary>
    public const string ProjectDefaultKeyCode = "gf.settings.key.project_default_detail";

    /// <summary>Stable code for raw path or resource string values.</summary>
    public const string ForbiddenStringValueCode = "gf.settings.value.forbidden_reference";

    /// <summary>Stable code for non-finite numeric values.</summary>
    public const string NonFiniteNumberValueCode = "gf.settings.value.non_finite_number";

    /// <summary>Stable code for non-plain object values.</summary>
    public const string ForbiddenObjectValueCode = "gf.settings.value.forbidden_object";

    /// <summary>Stable code for invalid JSON object member keys.</summary>
    public const string InvalidObjectMemberKeyCode = "gf.settings.value.invalid_member_key";

    /// <summary>Validates and normalizes a stable settings key.</summary>
    public static SettingsValidationResult ValidateKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return SettingsValidationResult.Failure(CreateKeyDiagnostic(
                EmptyKeyCode,
                "Settings key is required.",
                key,
                "Provide a non-empty stable settings key such as audio.master_volume."));
        }

        var normalized = key.Trim();
        if (IsForbiddenReference(normalized))
        {
            return SettingsValidationResult.Failure(CreateKeyDiagnostic(
                ForbiddenKeyReferenceCode,
                "Settings keys cannot be raw resource paths, scene paths, URLs, or machine-local paths.",
                normalized,
                "Store settings under stable dotted keys and keep path/resource resolution in the owning adapter."));
        }

        if (IsProjectDefaultDetailKey(normalized))
        {
            return SettingsValidationResult.Failure(CreateKeyDiagnostic(
                ProjectDefaultKeyCode,
                "Settings keys cannot depend on Project Default implementation details.",
                normalized,
                "Use a Core-owned stable settings key that can survive Project Default removal or replacement."));
        }

        if (!SettingsKeyPattern().IsMatch(normalized))
        {
            return SettingsValidationResult.Failure(CreateKeyDiagnostic(
                MalformedKeyCode,
                "Settings key must use lowercase dot-separated framework segments.",
                normalized,
                "Use lowercase segments containing letters, numbers, and underscores, such as audio.master_volume."));
        }

        return SettingsValidationResult.KeySuccess(normalized);
    }

    /// <summary>Validates that a value is composed only of JSON-style plain values.</summary>
    public static SettingsValidationResult ValidateValue(object? value)
    {
        return TryNormalizePlainValue(value, out _, out var diagnostic)
            ? SettingsValidationResult.ValueSuccess()
            : SettingsValidationResult.Failure(diagnostic!);
    }

    /// <summary>Returns whether a value is unsafe to echo in diagnostic context.</summary>
    public static bool IsUnsafeDiagnosticContext(string value)
    {
        return IsForbiddenReference(value) ||
            value.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("credential", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool TryNormalizePlainValue(
        object? value,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        return TryNormalizePlainValue(value, "$", out normalizedValue, out diagnostic);
    }

    private static bool TryNormalizePlainValue(
        object? value,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        if (TryNormalizeScalar(value, path, out normalizedValue, out diagnostic))
        {
            return true;
        }

        if (diagnostic is not null)
        {
            return false;
        }

        var type = value!.GetType();
        if (value is IDictionary dictionary)
        {
            return TryNormalizeDictionary(dictionary, path, out normalizedValue, out diagnostic);
        }

        if (value is IEnumerable enumerable && IsSupportedArrayValue(type))
        {
            return TryNormalizeArray(enumerable, path, out normalizedValue, out diagnostic);
        }

        diagnostic = CreateForbiddenObjectDiagnostic(type, path);
        return false;
    }

    private static bool TryNormalizeScalar(
        object? value,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        normalizedValue = null;
        diagnostic = null;

        return value switch
        {
            null => true,
            string text => TryNormalizeString(text, path, out normalizedValue, out diagnostic),
            bool or byte or sbyte or short or ushort or int or uint or long or ulong or decimal =>
                AssignNormalizedValue(value, out normalizedValue),
            float floatValue => TryNormalizeFloat(floatValue, path, out normalizedValue, out diagnostic),
            double doubleValue => TryNormalizeDouble(doubleValue, path, out normalizedValue, out diagnostic),
            _ when IsForbiddenObjectType(value.GetType()) => FailForbiddenObject(value.GetType(), path, out diagnostic),
            _ => false
        };
    }

    private static bool TryNormalizeString(
        string text,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        normalizedValue = null;
        diagnostic = null;

        if (!IsForbiddenReference(text))
        {
            normalizedValue = text;
            return true;
        }

        diagnostic = CreateValueDiagnostic(
            ForbiddenStringValueCode,
            "Settings string values cannot store raw paths, resource paths, URLs, or machine-local paths.",
            typeof(string),
            path,
            "Store a stable key or id instead of a direct path or URL.");
        return false;
    }

    private static bool TryNormalizeFloat(
        float value,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        normalizedValue = null;
        diagnostic = null;

        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            diagnostic = CreateNonFiniteNumberDiagnostic(typeof(float), path);
            return false;
        }

        normalizedValue = value;
        return true;
    }

    private static bool TryNormalizeDouble(
        double value,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        normalizedValue = null;
        diagnostic = null;

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            diagnostic = CreateNonFiniteNumberDiagnostic(typeof(double), path);
            return false;
        }

        normalizedValue = value;
        return true;
    }

    private static bool AssignNormalizedValue(object value, out object? normalizedValue)
    {
        normalizedValue = value;
        return true;
    }

    private static bool FailForbiddenObject(
        Type valueType,
        string path,
        out SettingsValidationDiagnostic? diagnostic)
    {
        diagnostic = CreateForbiddenObjectDiagnostic(valueType, path);
        return false;
    }

    private static bool TryNormalizeDictionary(
        IDictionary dictionary,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        var copy = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key is not string key || !ObjectMemberKeyPattern().IsMatch(key))
            {
                normalizedValue = null;
                diagnostic = CreateValueDiagnostic(
                    InvalidObjectMemberKeyCode,
                    "Settings object member keys must be stable lowercase JSON field names.",
                    entry.Key?.GetType(),
                    path,
                    "Use lowercase member names containing letters, numbers, and underscores.");
                return false;
            }

            if (!TryNormalizePlainValue(entry.Value, $"{path}.{key}", out var child, out diagnostic))
            {
                normalizedValue = null;
                return false;
            }

            copy[key] = child;
        }

        normalizedValue = new ReadOnlyDictionary<string, object?>(copy);
        diagnostic = null;
        return true;
    }

    private static bool TryNormalizeArray(
        IEnumerable enumerable,
        string path,
        out object? normalizedValue,
        out SettingsValidationDiagnostic? diagnostic)
    {
        var copy = new List<object?>();
        var index = 0;
        foreach (var item in enumerable)
        {
            if (!TryNormalizePlainValue(item, $"{path}[{index}]", out var child, out diagnostic))
            {
                normalizedValue = null;
                return false;
            }

            copy.Add(child);
            index++;
        }

        normalizedValue = Array.AsReadOnly(copy.ToArray());
        diagnostic = null;
        return true;
    }

    private static SettingsValidationDiagnostic CreateKeyDiagnostic(
        string code,
        string message,
        string? key,
        string actionDescription)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(key))
        {
            context["settings_key"] = key.Trim();
        }

        return new SettingsValidationDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Error,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction("Fix settings key", actionDescription),
            context);
    }

    private static SettingsValidationDiagnostic CreateValueDiagnostic(
        string code,
        string message,
        Type? valueType,
        string path,
        string actionDescription)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["value_path"] = path
        };
        if (valueType is not null)
        {
            context["value_type"] = FormatType(valueType);
        }

        return new SettingsValidationDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Error,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction("Fix settings value", actionDescription),
            context);
    }

    private static SettingsValidationDiagnostic CreateNonFiniteNumberDiagnostic(Type valueType, string path)
    {
        return CreateValueDiagnostic(
            NonFiniteNumberValueCode,
            "Settings numbers must be finite JSON-compatible values.",
            valueType,
            path,
            "Replace NaN or infinity with an explicit finite number or omit the setting.");
    }

    private static SettingsValidationDiagnostic CreateForbiddenObjectDiagnostic(Type valueType, string path)
    {
        return CreateValueDiagnostic(
            ForbiddenObjectValueCode,
            "Settings values must be JSON-style plain values, not arbitrary object references.",
            valueType,
            path,
            "Store strings, numbers, booleans, nulls, arrays, or objects composed of plain values.");
    }

    private static bool IsProjectDefaultDetailKey(string value)
    {
        return value.StartsWith("project.default.", StringComparison.Ordinal) ||
            value.Contains("ProjectDefault", StringComparison.Ordinal) ||
            value.Contains("project_default", StringComparison.Ordinal);
    }

    private static bool IsForbiddenReference(string value)
    {
        var normalized = value.Trim();
        return normalized.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("user://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.StartsWith("~/", StringComparison.Ordinal) ||
            WindowsAbsolutePathPattern().IsMatch(normalized) ||
            normalized.Contains('/') ||
            normalized.Contains('\\');
    }

    private static bool IsForbiddenObjectType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return type.IsEnum ||
            ContainsAny(
                fullName,
                "Godot.",
                "GodotObject",
                "Node",
                "Resource",
                "Variant",
                "PackedScene",
                "Middleware",
                "ProjectDefault");
    }

    private static bool IsSupportedArrayValue(Type type)
    {
        if (type.IsArray)
        {
            return true;
        }

        var typeNamespace = type.Namespace ?? string.Empty;
        if (!typeNamespace.StartsWith("System.Collections", StringComparison.Ordinal))
        {
            return false;
        }

        return typeof(IList).IsAssignableFrom(type) ||
            type.GetInterfaces().Any(IsListInterface);
    }

    private static bool IsListInterface(Type type)
    {
        if (!type.IsGenericType)
        {
            return false;
        }

        var genericType = type.GetGenericTypeDefinition();
        return genericType == typeof(IList<>) ||
            genericType == typeof(IReadOnlyList<>);
    }

    private static string FormatType(Type type)
    {
        return string.IsNullOrWhiteSpace(type.FullName) ? type.Name : type.FullName;
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$", RegexOptions.CultureInvariant)]
    private static partial Regex SettingsKeyPattern();

    [GeneratedRegex(@"^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectMemberKeyPattern();

    [GeneratedRegex(@"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsAbsolutePathPattern();
}
