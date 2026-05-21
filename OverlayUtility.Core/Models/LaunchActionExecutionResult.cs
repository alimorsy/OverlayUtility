namespace OverlayUtility.Core.Models;

public sealed record LaunchActionExecutionResult
{
    public bool Success { get; }
    public string Message { get; }
    public DateTimeOffset ExecutedAtUtc { get; }

    private LaunchActionExecutionResult(bool success, string message, DateTimeOffset executedAtUtc)
    {
        Success = success;
        Message = message;
        ExecutedAtUtc = executedAtUtc;
    }

    public static LaunchActionExecutionResult Succeeded(DateTimeOffset executedAtUtc, string? message = null) =>
        new(true, message ?? "Launched successfully.", executedAtUtc);

    public static LaunchActionExecutionResult Failed(string message, DateTimeOffset executedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new(false, message, executedAtUtc);
    }
}
