namespace Outrider.Plugin;

/// <summary>
/// What other mods can ask Outrider about its bots, such as a mod that records raids. They find this class by its name, so
/// neither mod needs the other. Call it on the main thread. The names here must stay.
/// </summary>
public static class OutriderInfo
{
    /// <param name="body">The game's number of the bot's body, <c>Player.Id</c>.</param>
    /// <returns>What Outrider makes this bot do, such as "Overwatch: search", or null while the game controls it.</returns>
    public static string? Doing(int body) => GameHooks.Runtime?.DoingOf(body);

    /// <returns>Its personality and skill as the inside of a JSON object, or null when they are not chosen yet.</returns>
    public static string? Character(int body) => GameHooks.Runtime?.CharacterOf(body);

    /// <returns>A JSON list of the places that draw PMCs, each with name, x, y and z.</returns>
    public static string HotZones() => GameHooks.Runtime?.HotZonesAsText() ?? "[]";
}
