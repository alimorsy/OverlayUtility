using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Collections.ObjectModel;

namespace OverlayUtility.App.ViewModels;

public sealed partial class AiChatWindowViewModel : ObservableObject, IDisposable
{
    private const string ErrorSource = "AiChatWindow";

    private const string SystemPrompt = """
        You are the Overlay Utility assistant.
        Be concise but helpful.
        Use web search when it would materially improve accuracy or freshness.
        Prefer practical answers with clear next steps when the user is asking for recommendations or current information.
        """;

    private readonly IAiAssistantService _aiAssistantService;
    private readonly IAppErrorReporter _errorReporter;
    private readonly List<AiChatMessage> _conversation = [];
    private CancellationTokenSource? _inFlightRequestCts;
    private string _inputText = string.Empty;
    private bool _isBusy;
    private string _statusText = "Ready.";
    private bool _disposed;

    public AiChatWindowViewModel(IAiAssistantService aiAssistantService, IAppErrorReporter errorReporter)
    {
        _aiAssistantService = aiAssistantService;
        _errorReporter = errorReporter;
        Messages = new ObservableCollection<AiChatMessageItemViewModel>();
        SendCommand = new AsyncRelayCommand(SendAsync, CanSend);
        ClearCommand = new RelayCommand(ClearConversation);
        RefreshAssistantStatus();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        // Cancel any in-flight AI request so a closed window doesn't keep a request alive.
        _inFlightRequestCts?.Cancel();
        _inFlightRequestCts?.Dispose();
        _inFlightRequestCts = null;
    }

    public ObservableCollection<AiChatMessageItemViewModel> Messages { get; }

    public IAsyncRelayCommand SendCommand { get; }

    public IRelayCommand ClearCommand { get; }

    public string WindowTitle => "AI Assistant";

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value))
            {
                SendCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                SendCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public void PrepareForShow()
    {
        RefreshAssistantStatus();
        if (Messages.Count == 0)
        {
            Messages.Add(new AiChatMessageItemViewModel("Assistant", "Ask anything. Web search is enabled for current/fresh questions.", isUser: false));
        }
    }

    private bool CanSend()
    {
        return !IsBusy && !string.IsNullOrWhiteSpace(InputText);
    }

    private async Task SendAsync()
    {
        var prompt = InputText.Trim();
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return;
        }

        InputText = string.Empty;
        Messages.Add(new AiChatMessageItemViewModel("You", prompt, isUser: true));
        _conversation.Add(new AiChatMessage(AiChatRole.User, prompt));

        IsBusy = true;
        StatusText = "Thinking...";

        // Each send owns its own CTS. Dispose() cancels the outstanding request so closing
        // the chat window doesn't let a long-running AI call keep chewing on the network.
        _inFlightRequestCts?.Cancel();
        _inFlightRequestCts?.Dispose();
        _inFlightRequestCts = new CancellationTokenSource();
        var cancellationToken = _inFlightRequestCts.Token;

        try
        {
            var requestMessages = new List<AiChatMessage>
            {
                new(AiChatRole.System, SystemPrompt),
            };
            requestMessages.AddRange(_conversation);

            var response = await _aiAssistantService.SendAsync(
                new AiAssistantRequest(
                    Messages: requestMessages,
                    EnableWebSearch: true,
                    ReasoningEffort: "medium",
                    Verbosity: "medium"),
                cancellationToken);

            if (!response.Success)
            {
                var errorText = response.ErrorMessage ?? "The AI request failed.";
                Messages.Add(new AiChatMessageItemViewModel("Assistant", errorText, isUser: false));
                StatusText = errorText;
                _errorReporter.Report(
                    ErrorSource,
                    "Send AI assistant request",
                    exception: null,
                    severity: ErrorSeverity.Warning,
                    message: errorText);
                return;
            }

            _conversation.Add(new AiChatMessage(AiChatRole.Assistant, response.Content));
            Messages.Add(new AiChatMessageItemViewModel("Assistant", response.Content, isUser: false));
            StatusText = $"Answered with {response.Model}.";
        }
        catch (OperationCanceledException)
        {
            // User closed the window or fired another send. Not a real error.
            StatusText = "Request cancelled.";
        }
        catch (Exception ex)
        {
            var errorText = $"AI assistant failed: {ex.Message}";
            Messages.Add(new AiChatMessageItemViewModel("Assistant", errorText, isUser: false));
            StatusText = errorText;
            _errorReporter.Report(ErrorSource, "Send AI assistant request", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearConversation()
    {
        try
        {
            _conversation.Clear();
            Messages.Clear();
            RefreshAssistantStatus();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Clear AI assistant conversation", ex);
        }
    }

    private void RefreshAssistantStatus()
    {
        var status = _aiAssistantService.GetStatus();
        StatusText = status.SecondaryText;
    }
}
