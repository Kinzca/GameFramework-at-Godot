namespace GameFrameworkManager.Core.Models;

public sealed record ValidationMessage(
    string Severity,
    string Id,
    string Message);
