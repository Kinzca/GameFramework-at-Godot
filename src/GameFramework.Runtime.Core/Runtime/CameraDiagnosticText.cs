namespace GameFrameworkAtGodot.Core;

internal static class CameraDiagnosticText
{
    public static string RequireCode(string? code, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code, parameterName);
        var trimmed = code.Trim();
        var parts = trimmed.Split('.');
        if (parts.Length < 2 || parts.Any(part => part.Length == 0))
        {
            throw new ArgumentException("Camera diagnostic codes must use lowercase dotted format.", parameterName);
        }

        foreach (var character in trimmed)
        {
            var valid = character == '.' ||
                character is >= 'a' and <= 'z' ||
                character is >= '0' and <= '9' ||
                character == '_';
            if (!valid)
            {
                throw new ArgumentException("Camera diagnostic codes must use lowercase dotted format.", parameterName);
            }
        }

        return trimmed;
    }

    public static string SanitizeMessage(string? message, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message, parameterName);
        var trimmed = message.Trim();
        return LooksLikeRuntimeObjectReference(trimmed) ? "[redacted]" : trimmed;
    }

    private static bool LooksLikeRuntimeObjectReference(string value)
    {
        var normalized = value.Replace('\\', '/');
        return normalized.Contains("://", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("/root", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains(".tscn", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("node(", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("resource(", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("object(", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("object reference", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("adapter object", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("runtime object", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("native object", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("plugin object", StringComparison.OrdinalIgnoreCase);
    }
}
