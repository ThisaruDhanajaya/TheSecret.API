namespace TheSecret.Services.Implementations;

// Shared across request scopes. Restarting the API still invalidates old sessions.
public sealed class AuthSession
{
    public string Version { get; } = Guid.NewGuid().ToString("N");
}
