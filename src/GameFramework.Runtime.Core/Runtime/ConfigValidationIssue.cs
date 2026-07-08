using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation issue emitted by GF-CONFIG validation.
/// </summary>
public sealed record ConfigValidationIssue
{
    /// <summary>Creates a generated configuration validation issue.</summary>
    public ConfigValidationIssue(
        ConfigValidationSeverity severity,
        string code,
        string message,
        string? tableKey = null,
        string? rowKey = null,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Severity = severity;
        Code = code.Trim();
        SystemId = "GF-CONFIG";
        Message = message.Trim();
        TableKey = string.IsNullOrWhiteSpace(tableKey) ? null : tableKey.Trim();
        RowKey = string.IsNullOrWhiteSpace(rowKey) ? null : rowKey.Trim();
        Context = context is null || context.Count == 0
            ? ReadOnlyDictionary<string, string>.Empty
            : new ReadOnlyDictionary<string, string>(
                context.ToDictionary(
                    pair => RequireContextKey(pair.Key),
                    pair => pair.Value?.Trim() ?? string.Empty,
                    StringComparer.Ordinal));
    }

    /// <summary>Gets the issue severity.</summary>
    public ConfigValidationSeverity Severity { get; }

    /// <summary>Gets the stable lowercase dotted issue code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning systems-index id for diagnostics routing.</summary>
    public string SystemId { get; }

    /// <summary>Gets the human-readable issue message.</summary>
    public string Message { get; }

    /// <summary>Gets the generated table key affected by this issue, when applicable.</summary>
    public string? TableKey { get; }

    /// <summary>Gets the generated row key affected by this issue, when applicable.</summary>
    public string? RowKey { get; }

    /// <summary>Gets sanitized plain context values for diagnostics and evidence.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    private static string RequireContextKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return key.Trim();
    }
}
