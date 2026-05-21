using Avalonia.Layout;

namespace OverlayUtility.App.ViewModels;

public sealed class AiChatMessageItemViewModel
{
    public AiChatMessageItemViewModel(
        string roleLabel,
        string content,
        bool isUser)
    {
        RoleLabel = roleLabel;
        Content = content;
        IsUser = isUser;
    }

    public string RoleLabel { get; }

    public string Content { get; }

    public bool IsUser { get; }

    public HorizontalAlignment Alignment => IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left;
}
