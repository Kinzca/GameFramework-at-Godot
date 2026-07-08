namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result state for loading GF-VERSION build metadata.
/// </summary>
public enum VersionBuildInfoLoadStatus
{
    /// <summary>Metadata loaded and validated successfully.</summary>
    Succeeded,

    /// <summary>The configured metadata source was missing.</summary>
    MissingFile,

    /// <summary>The metadata source was not valid JSON.</summary>
    InvalidJson,

    /// <summary>The JSON shape or schema version is unsupported.</summary>
    InvalidSchema,

    /// <summary>A mandatory metadata field is missing, blank, or typed incorrectly.</summary>
    MissingMandatoryField,

    /// <summary>A metadata field uses a value outside the supported policy set.</summary>
    UnsupportedValue,

    /// <summary>A metadata field contains an unsafe local path or raw machine state.</summary>
    UnsafeValue,

    /// <summary>A metadata key or value appears to contain a token, credential, or secret.</summary>
    SecretValue,

    /// <summary>The source adapter failed without exposing unsafe details.</summary>
    SourceFailure
}
