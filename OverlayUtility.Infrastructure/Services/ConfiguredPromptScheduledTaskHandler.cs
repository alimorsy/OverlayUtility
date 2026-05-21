using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Text.Json;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ConfiguredPromptScheduledTaskHandler : IScheduledTaskHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly IAiAssistantService _aiAssistantService;
    private readonly IAppDataDirectoryProvider _appDataDirectoryProvider;
    private readonly INotificationService _notificationService;

    public ConfiguredPromptScheduledTaskHandler(
        IAiAssistantService aiAssistantService,
        INotificationService notificationService,
        IAppDataDirectoryProvider appDataDirectoryProvider)
    {
        _aiAssistantService = aiAssistantService;
        _notificationService = notificationService;
        _appDataDirectoryProvider = appDataDirectoryProvider;
    }

    public ScheduledTaskHandlerKind Kind => ScheduledTaskHandlerKind.ConfiguredPromptAi;

    public async Task<ScheduledTaskExecutionResult> ExecuteAsync(
        ScheduledTaskDefinition definition,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(definition.ConfigurationPath))
        {
            return new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"Task configuration file was not found for '{definition.Name}'.",
                Details: definition.ConfigurationPath);
        }

        ConfiguredPromptTaskConfiguration? configuration;
        try
        {
            await using var stream = File.OpenRead(definition.ConfigurationPath);
            configuration = await JsonSerializer.DeserializeAsync<ConfiguredPromptTaskConfiguration>(
                stream,
                JsonOptions,
                cancellationToken);
        }
        // Narrow to the file-IO and JSON-parsing families. Any other exception (NRE,
        // argument mismatch, etc.) is a bug in our code and should not be translated
        // into a generic "could not parse" failure result.
        catch (Exception ex) when (ex is JsonException
            or IOException
            or UnauthorizedAccessException
            or NotSupportedException)
        {
            return new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"Task configuration for '{definition.Name}' could not be parsed.",
                Details: ex.ToString());
        }

        if (configuration is null)
        {
            return new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"Task configuration for '{definition.Name}' is empty.");
        }

        var request = new AiAssistantRequest(
            Messages: BuildMessages(configuration),
            EnableWebSearch: configuration.EnableWebSearch,
            Model: configuration.Model,
            ReasoningEffort: configuration.ReasoningEffort,
            Verbosity: configuration.Verbosity);
        var response = await _aiAssistantService.SendAsync(request, cancellationToken);

        if (!response.Success)
        {
            await _notificationService.NotifyAsync(
                configuration.NotificationTitle,
                response.ErrorMessage ?? "AI task failed.",
                cancellationToken);

            return new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"AI task '{definition.Name}' failed.",
                Details: response.ErrorMessage);
        }

        string? outputPath;
        string? writeFailureDetails = null;
        try
        {
            outputPath = await WriteOutputIfRequestedAsync(definition, configuration, response.Content, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // File-write failure is distinct from AI failure: the AI call succeeded and the
            // user still deserves to see the content. Notify, but record the write failure
            // separately so the run history makes the cause visible.
            outputPath = null;
            writeFailureDetails = ex.ToString();
        }

        var notificationMessage = ExtractNotificationMessage(response.Content, outputPath);

        await _notificationService.NotifyAsync(
            configuration.NotificationTitle,
            notificationMessage,
            cancellationToken);

        if (writeFailureDetails is not null)
        {
            return new ScheduledTaskExecutionResult(
                Success: false,
                Summary: $"AI task '{definition.Name}' completed but the report could not be saved.",
                Details: writeFailureDetails);
        }

        return new ScheduledTaskExecutionResult(
            Success: true,
            Summary: $"AI task '{definition.Name}' completed.",
            Details: outputPath is null
                ? response.Content
                : $"{notificationMessage}{Environment.NewLine}{Environment.NewLine}Saved to: {outputPath}");
    }

    private static IReadOnlyList<AiChatMessage> BuildMessages(ConfiguredPromptTaskConfiguration configuration)
    {
        var messages = new List<AiChatMessage>();

        if (!string.IsNullOrWhiteSpace(configuration.SystemPrompt))
        {
            messages.Add(new AiChatMessage(AiChatRole.System, configuration.SystemPrompt));
        }

        messages.Add(new AiChatMessage(AiChatRole.User, configuration.UserPrompt));
        return messages;
    }

    private async Task<string?> WriteOutputIfRequestedAsync(
        ScheduledTaskDefinition definition,
        ConfiguredPromptTaskConfiguration configuration,
        string content,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(configuration.OutputFileName))
        {
            return null;
        }

        var safeFileName = Path.GetFileName(configuration.OutputFileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            safeFileName = $"{definition.Id}.md";
        }

        var outputPath = Path.Combine(_appDataDirectoryProvider.GetReportsDirectory(), safeFileName);
        await File.WriteAllTextAsync(outputPath, content, cancellationToken);
        return outputPath;
    }

    private static string ExtractNotificationMessage(string content, string? outputPath)
    {
        var firstNonEmptyLine = content
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(firstNonEmptyLine))
        {
            return firstNonEmptyLine.Length <= 180
                ? firstNonEmptyLine
                : $"{firstNonEmptyLine[..177]}...";
        }

        return outputPath is null
            ? "AI task completed."
            : $"AI task completed. Report saved to {Path.GetFileName(outputPath)}.";
    }
}
