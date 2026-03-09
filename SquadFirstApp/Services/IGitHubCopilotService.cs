using SquadFirstApp.Models;

namespace SquadFirstApp.Services;

public interface IGitHubCopilotService
{
    Task<string> SendMessageAsync(IList<ChatMessage> history, CancellationToken cancellationToken = default);
}
