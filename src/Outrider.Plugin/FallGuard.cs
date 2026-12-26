using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.AI;

namespace Outrider.Plugin;

/// <summary>Puts a bot that falls out of the map back to where it last stood.</summary>
internal sealed class FallGuard(Action<BlackboxRecord> record)
{
    private const float GroundBelow = 2;
    private readonly FallWatch _watch = new();
    private readonly HashSet<int> _seen = [];

    public int Rescued { get; private set; }

    /// <summary>Bots that appeared where nobody can walk.</summary>
    public int SpawnedOffGround { get; private set; }

    /// <summary>About once a second for every bot.</summary>
    public void See(BotHandle bot, float now)
    {
        // Special types can stand in scripted places far below the map.
        if (bot.Protected)
        {
            return;
        }

        Vector3 position = bot.Position();
        bool onGround = NavMesh.SamplePosition(position, out _, GroundBelow, NavMesh.AllAreas);
        if (_seen.Add(bot.Id) && !onGround)
        {
            SpawnedOffGround++;
            record(new NoteRecord(now, FormattableString.Invariant($"Bot {bot.Id} ({bot.BotType}) appeared off the walkable ground at {position.x:F1}, {position.y:F1}, {position.z:F1}")));
        }

        if (_watch.See(bot.Id, BotHandle.ToCore(position), onGround) is { } safe)
        {
            Rescued++;
            bot.PutAt(new Vector3(safe.X, safe.Y, safe.Z));
            record(new NoteRecord(now, FormattableString.Invariant($"Bot {bot.Id} ({bot.BotType}) fell from {safe.X:F1}, {safe.Y:F1}, {safe.Z:F1} to a height of {position.y:F1} and was put back")));
        }
    }

    public void Remove(int bot)
    {
        _watch.Remove(bot);
        _seen.Remove(bot);
    }
}
