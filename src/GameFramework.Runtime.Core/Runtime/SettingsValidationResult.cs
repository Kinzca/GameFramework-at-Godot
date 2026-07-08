namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for settings key or value validation.
/// </summary>
public sealed record SettingsValidationResult
{
    private SettingsValidationResult(string? normalizedKey, IReadOnlyList<SettingsValidationDiagnostic> diagnostics)
    {
        NormalizedKey = normalizedKey;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets whether validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets the normalized settings key when key validation succeeds.</summary>
    public string? NormalizedKey { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<SettingsValidationDiagnostic> Diagnostics { get; }

    /// <summary>Gets the first diagnostic when validation fails.</summary>
    public SettingsValidationDiagnostic? FirstDiagnostic => Diagnostics.Count == 0 ? null : Diagnostics[0];

    /// <summary>Creates a successful key validation result.</summary>
    public static SettingsValidationResult KeySuccess(string normalizedKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedKey);
        return new SettingsValidationResult(normalizedKey.Trim(), Array.Empty<SettingsValidationDiagnostic>());
    }

    /// <summary>Creates a successful value validation result.</summary>
    public static SettingsValidationResult ValueSuccess()
    {
        return new SettingsValidationResult(null, Array.Empty<SettingsValidationDiagnostic>());
    }

    /// <summary>Creates a failed validation result.</summary>
    public static SettingsValidationResult Failure(SettingsValidationDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new SettingsValidationResult(null, Array.AsReadOnly([diagnostic]));
    }
}
