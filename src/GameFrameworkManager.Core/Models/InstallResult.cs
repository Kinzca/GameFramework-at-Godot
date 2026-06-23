namespace GameFrameworkManager.Core.Models;

public sealed record InstallResult(
    string Id,
    bool Installed,
    bool Skipped,
    string Message,
    string TargetPath);
