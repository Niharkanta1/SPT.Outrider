using Outrider.Core;

namespace Outrider.Plugin;

/// <summary>
/// The game's own cover places of the map, by position. The game's search for them also depends on where the bot last was,
/// allocates a list and misses places.
/// </summary>
internal sealed class CoverMap
{
    private readonly Il2CppSystem.Collections.Generic.List<GroupPoint>? _points;
    private readonly Vec3[] _positions;
    private readonly bool[] _edges;
    private readonly PointGrid _grid;

    /// <summary>Reads every place once, so create it while the raid loads.</summary>
    public CoverMap(AICoversData? data)
    {
        _points = data?.Points;
        int count = _points?.Count ?? 0;
        _positions = new Vec3[count];
        _edges = new bool[count];
        for (int i = 0; i < count; i++)
        {
            GroupPoint point = _points![i];
            _positions[i] = BotHandle.ToCore(point.Position);
            _edges[i] = point.CanLookLeft || point.CanLookRight;
        }

        _grid = new PointGrid(_positions);
    }

    public int Count => _positions.Length;

    public void Near(Vec3 centre, float distance, List<int> found) => _grid.Near(centre, distance, found);

    public Vec3 PositionOf(int place) => _positions[place];

    /// <summary>A bot can lean out of it to at least one side.</summary>
    public bool HasEdge(int place) => _edges[place];

    /// <returns>The place as this bot's game code knows it, or null when the bot cannot use it now.</returns>
    public CustomNavigationPoint? For(BotHandle bot, int place) => bot.OwnView(_points![place]) is { } own && bot.CanUse(own) ? own : null;
}
