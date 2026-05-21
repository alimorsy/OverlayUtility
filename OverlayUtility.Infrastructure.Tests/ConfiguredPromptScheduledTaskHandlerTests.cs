using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;
using System.Text.Json;

namespace OverlayUtility.Infrastructure.Tests;

public sealed class ConfiguredPromptScheduledTaskHandlerTests : IDisposable
{
    private readonly string _tempDirectory;

    public ConfiguredPromptScheduledTaskHandlerTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "OverlayUtility.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
    }

    [Fact]
    public async Task ExecuteAsync_Loads_Config_Calls_Ai_And_Writes_Report()
    {
        var configurationPath = Path.Combine(_tempDirectory, "egypt-sales-check.json");
        await File.WriteAllTextAsync(
            configurationPath,
            JsonSerializer.Serialize(
                new ConfiguredPromptTaskConfiguration(
                    NotificationTitle: "Egypt Sales Watch",
                    SystemPrompt: "System prompt",
                    UserPrompt: "Find deals in Egypt.",
                    EnableWebSearch: true,
                    Model: "gpt-5.4",
                    ReasoningEffort: "high",
                    Verbosity: "medium",
                    OutputFileName: "egypt-sales-check.md")));

        var aiService = new RecordingAiAssistantService();
        var notifications = new RecordingNotificationService();
        var appDataDirectoryProvider = new TestAppDataDirectoryProvider(_tempDirectory);
        var handler = new ConfiguredPromptScheduledTaskHandler(aiService, notifications, appDataDirectoryProvider);

        var result = await handler.ExecuteAsync(
            new ScheduledTaskDefinition(
                Id: "egypt-sales-check",
                Name: "Egypt Sales Check",
                HandlerKind: ScheduledTaskHandlerKind.ConfiguredPromptAi,
                ConfigurationPath: configurationPath,
                Enabled: true,
                Schedule: ScheduledTaskSchedule.DailyAt(new TimeOnly(10, 0)),
                LastStartedAtUtc: null,
                LastCompletedAtUtc: null,
                LastSucceededAtUtc: null),
            CancellationToken.None);

        Assert.True(result.Success);
        Assert.Single(aiService.Requests);
        Assert.True(aiService.Requests[0].EnableWebSearch);
        Assert.Contains(aiService.Requests[0].Messages, message => message.Role == AiChatRole.User && message.Content.Contains("Find deals", StringComparison.Ordinal));
        Assert.Single(notifications.Items);

        var reportPath = Path.Combine(appDataDirectoryProvider.GetReportsDirectory(), "egypt-sales-check.md");
        Assert.True(File.Exists(reportPath));
        var report = await File.ReadAllTextAsync(reportPath);
        Assert.Contains("Great SSD deal", report);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    private sealed class RecordingAiAssistantService : IAiAssistantService
    {
        public List<AiAssistantRequest> Requests { get; } = [];

        public AiAssistantStatusSnapshot GetStatus()
        {
            return new AiAssistantStatusSnapshot(true, "gpt-5.4", "Ask AI", "Ready");
        }

        public Task<AiAssistantResponse> SendAsync(AiAssistantRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(
                new AiAssistantResponse(
                    Success: true,
                    Content: "Great SSD deal in Egypt\n\n- Store: Example Store",
                    Model: "gpt-5.4",
                    ReceivedAtUtc: DateTimeOffset.UtcNow));
        }
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<(string Title, string Message)> Items { get; } = [];

        public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
        {
            Items.Add((title, message));
            return Task.CompletedTask;
        }
    }

}
