namespace GameFrameworkManager.Core.Models;

public sealed record UninstallResult(
    string Id,
    bool Uninstalled,
    bool Skipped,
    int RemovedFileCount,
    int PreservedFileCount,
    string Message,
    string TargetPath,
    string PreservedPath = "");
