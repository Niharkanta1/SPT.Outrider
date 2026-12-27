using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Developer aid: counts how bots get through doorways and in which state the door is, native bots and
/// ours apart, so that ours can be compared with the game's own behaviour.
/// </summary>
internal sealed class DoorWatch(DoorMap doors, Action<string> note)
{
    private const float Near = 2;
    private const float Beside = 0.8f;
    private const float LongWait = 4;
    private const int MaxNotes = 30;
    private readonly Dictionary<int, Visit> _visits = [];
    private int _notes;

    /// <summary>By who controlled the bot and the state of the door when the bot reached the far side.</summary>
    public Dictionary<(bool Ours, string State), Tally> Crossings { get; } = [];

    /// <summary>Call about ten times a second for every living bot.</summary>
    public void See(BotHandle bot, float now)
    {
        Vector3 position = bot.Position();
        KnownDoor? door = Nearest(position);
        if (door is null)
        {
            _visits.Remove(bot.Id);
            return;
        }

        float side = Vector3.Dot(position - door.Middle, door.Through);
        if (!_visits.TryGetValue(bot.Id, out Visit? visit) || visit.Door != door || visit.Ours != bot.Held)
        {
            _visits[bot.Id] = new Visit(door, bot.Held, now, side);
            return;
        }

        // Counts only bots that go through the frame, not along the wall.
        if (side * visit.Side < 0 && door.DistanceTo(position) <= Beside)
        {
            string state = door.State();
            if (!Crossings.TryGetValue((bot.Held, state), out Tally? tally))
            {
                Crossings.Add((bot.Held, state), tally = new Tally());
            }

            float waited = now - visit.Since;
            tally.Count++;
            tally.Seconds += waited;
            if (state == "Shut")
            {
                Note(bot, door, $"crossed a shut door after {waited:F1} s");
            }

            _visits[bot.Id] = new Visit(door, bot.Held, now, side) { Noted = true };
        }
        else if (bot.Held && !visit.Noted && now - visit.Since >= LongWait)
        {
            visit.Noted = true;
            Note(bot, door, $"at a door for {LongWait} s");
        }
    }

    private void Note(BotHandle bot, KnownDoor door, string what)
    {
        if (_notes++ < MaxNotes)
        {
            note($"Bot {bot.Id} ({(bot.Held ? "ours" : "native")}) {what}. Door {door.Details()}. Door code: {bot.DoorThoughts()}");
        }
    }

    private KnownDoor? Nearest(Vector3 position)
    {
        KnownDoor? nearest = null;
        float best = Near;
        foreach (KnownDoor door in doors.Doors)
        {
            float distance = door.DistanceTo(position);
            if (distance <= best)
            {
                best = distance;
                nearest = door;
            }
        }

        return nearest;
    }

    internal sealed class Tally
    {
        public int Count { get; set; }

        /// <summary>Total time the bots spent within reach before they got through.</summary>
        public float Seconds { get; set; }
    }

    private sealed record Visit(KnownDoor Door, bool Ours, float Since, float Side)
    {
        public bool Noted { get; set; }
    }
}
