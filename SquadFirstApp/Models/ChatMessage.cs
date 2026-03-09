namespace SquadFirstApp.Models;

public enum MessageRole
{
    System,
    User,
    Assistant
}

public class ChatMessage
{
    public MessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
