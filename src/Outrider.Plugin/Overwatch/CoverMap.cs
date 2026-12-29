using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// The game's own cover places of the map, by position. The game's search for them also depends on where the bot last was,
/// allocates a list and misses places.
/// </summary>
internal sealed class CoverMap
{
    private readonly Il2CppSystem.Collections.Generic.List<GroupPoint>? _points;
    private readonly List<int> _index = [];
    private readonly List<Vec3> _positions = [];
    private readonly List<bool> _edges = [];
    private readonly PointGrid _grid;

    /// <summary>Reads every place once, so create it while the raid loads. Leaves out places in danger.</summary>
    public CoverMap(AICoversData? data, DangerMap dangers)
    {
        _points = data?.Points;
        int count = _points?.Count ?? 0;
        for (int i = 0; i < count; i++)
        {
            GroupPoint point = _points![i];
            Vec3 position = BotHandle.ToCore(point.Position);
            if (!dangers.IsNear(position, DangerMap.WalkMargin))
            {
                _index.Add(i);
                _positions.Add(position);
                _edges.Add(point.CanLookLeft || point.CanLookRight);
            }
        }

        _grid = new PointGrid(_positions);
    }

    public int Count => _positions.Count;

    public IEnumerable<Vec3> Positions => _positions;

    public void Near(Vec3 centre, float distance, List<int> found) => _grid.Near(centre, distance, found);

    public Vec3 PositionOf(int place) => _positions[place];

    /// <summary>A bot can lean out of it to at least one side.</summary>
    public bool HasEdge(int place) => _edges[place];

    /// <summary>Tells the game that this bot must not choose the place for a while.</summary>
    public void Avoid(BotHandle bot, int place, float seconds) => bot.OwnView(_points![_index[place]])?.Spotted(seconds);

    /// <returns>The place as this bot's game code knows it, or null when the bot cannot use it now.</returns>
    public CustomNavigationPoint? For(BotHandle bot, int place) => bot.OwnView(_points![_index[place]]) is { } own && bot.CanUse(own) ? own : null;
}
