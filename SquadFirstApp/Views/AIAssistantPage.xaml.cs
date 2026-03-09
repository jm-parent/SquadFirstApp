using System.Collections.ObjectModel;
using SquadFirstApp.Models;
using SquadFirstApp.Services;

namespace SquadFirstApp.Views;

public partial class AIAssistantPage : ContentPage
{
    private readonly IGitHubCopilotService _copilotService;
    private readonly List<ChatMessage> _history = new();
    private readonly ObservableCollection<ChatMessage> _messages = new();

    public AIAssistantPage(IGitHubCopilotService copilotService)
    {
        InitializeComponent();
        _copilotService = copilotService;
        MessagesCollectionView.ItemsSource = _messages;
    }

    private async void OnSendClicked(object? sender, EventArgs e)
    {
        var text = MessageEntry.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var userMessage = new ChatMessage { Role = MessageRole.User, Content = text };
        _history.Add(userMessage);
        _messages.Add(userMessage);
        MessageEntry.Text = string.Empty;

        SendButton.IsEnabled = false;
        LoadingIndicator.IsRunning = true;
        LoadingIndicator.IsVisible = true;

        try
        {
            var response = await _copilotService.SendMessageAsync(_history);

            var assistantMessage = new ChatMessage { Role = MessageRole.Assistant, Content = response };
            _history.Add(assistantMessage);
            _messages.Add(assistantMessage);

            if (_messages.Count > 0)
                MessagesCollectionView.ScrollTo(_messages.Count - 1, animate: true);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Erreur", $"Une erreur est survenue : {ex.Message}", "OK");
        }
        finally
        {
            SendButton.IsEnabled = true;
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
        }
    }
}
