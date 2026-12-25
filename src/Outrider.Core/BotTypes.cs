namespace Outrider.Core;

public static class BotTypes
{
    private static readonly string[] ProtectedPrefixes =
        ["boss", "follower", "sectant", "infected", "shooterBTR", "gifter", "peaceful", "ravangeZryachiy", "marksman"];

    /// <summary>Bots with scripted behaviour stay with the game's own AI.</summary>
    public static bool IsProtected(string type) =>
        ProtectedPrefixes.Any(prefix => type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
