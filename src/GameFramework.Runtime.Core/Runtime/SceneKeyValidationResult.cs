namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for scene-key or local scene-path validation.
/// </summary>
public sealed record SceneKeyValidationResult
{
    private SceneKeyValidationResult(string? normalizedValue, IReadOnlyList<SceneKeyValidationDiagnostic> diagnostics)
    {
        NormalizedValue = normalizedValue;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets whether validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets the normalized value when validation succeeds.</summary>
    public string? NormalizedValue { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<SceneKeyValidationDiagnostic> Diagnostics { get; }

    /// <summary>Gets the first diagnostic when validation fails.</summary>
    public SceneKeyValidationDiagnostic? FirstDiagnostic => Diagnostics.Count == 0 ? null : Diagnostics[0];

    /// <summary>Creates a successful validation result.</summary>
    public static SceneKeyValidationResult Success(string normalizedValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedValue);
        return new SceneKeyValidationResult(normalizedValue.Trim(), Array.Empty<SceneKeyValidationDiagnostic>());
    }

    /// <summary>Creates a failed validation result.</summary>
    public static SceneKeyValidationResult Failure(SceneKeyValidationDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new SceneKeyValidationResult(null, Array.AsReadOnly([diagnostic]));
    }
}
