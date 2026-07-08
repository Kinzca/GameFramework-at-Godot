namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain aggregate result for validating generated config resource keys against GF-RESOURCE.
/// </summary>
public sealed record ResourceConfigCatalogValidationResult
{
    /// <summary>Creates an aggregate generated config resource-key validation result.</summary>
    public ResourceConfigCatalogValidationResult(IEnumerable<ResourceConfigCatalogKeyCheck> checks)
    {
        ArgumentNullException.ThrowIfNull(checks);

        var copy = checks.ToArray();
        if (copy.Any(check => check is null))
        {
            throw new ArgumentException("Config catalog validation checks cannot contain null values.", nameof(checks));
        }

        Checks = Array.AsReadOnly(copy);
    }

    /// <summary>Gets whether every supplied generated key passed validation.</summary>
    public bool Succeeded => Checks.Count > 0 && Checks.All(check => check.Succeeded);

    /// <summary>Gets all per-key validation checks.</summary>
    public IReadOnlyList<ResourceConfigCatalogKeyCheck> Checks { get; }

    /// <summary>Gets failed key checks, if any.</summary>
    public IReadOnlyList<ResourceConfigCatalogKeyCheck> FailedChecks =>
        Checks.Where(check => !check.Succeeded).ToArray();
}
