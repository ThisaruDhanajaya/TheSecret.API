namespace TheSecret.Services.Interfaces;

public interface IAiChatService
{
    Task<string> AskAsync(
        string message,
        IReadOnlyList<AiChatTurn>? history = null,
        CancellationToken cancellationToken = default);
}

public sealed record AiChatTurn(string Role, string Text);
