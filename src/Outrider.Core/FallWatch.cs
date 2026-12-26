namespace Outrider.Core;

/// <summary>Notices bots that fall out of the map. Asked about once a second.</summary>
public sealed class FallWatch
{
    /// <summary>No building or cliff that a bot walks down is this high within two seconds.</summary>
    public const float Depth = 15;
    private readonly Dictionary<int, State> _states = [];

    /// <param name="onGround">Walkable ground is right below the bot.</param>
    /// <returns>Where to put the bot back, or null when all is well.</returns>
    public Vec3? See(int bot, Vec3 position, bool onGround)
    {
        if (!_states.TryGetValue(bot, out State? state))
        {
            _states.Add(bot, state = new State());
        }

        float dropped = state.Before is { } before ? before.Y - position.Y : 0;
        state.Before = position;
        if (onGround)
        {
            state.Safe = position;
            state.Falling = 0;
            return null;
        }

        state.Falling = dropped > 2 ? state.Falling + 1 : 0;
        if (state.Safe is not { } safe || state.Falling < 2 || safe.Y - position.Y < Depth)
        {
            return null;
        }

        state.Falling = 0;
        state.Before = safe;
        return safe;
    }

    public void Remove(int bot) => _states.Remove(bot);

    private sealed class State
    {
        public Vec3? Safe;
        public Vec3? Before;
        public int Falling;
    }
}
