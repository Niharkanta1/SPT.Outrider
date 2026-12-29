using System.Text.Json;
using System.Text.Json.Serialization;

namespace Outrider.Core.Recording;

/// <summary>One line of a recording. Holds copied values only.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "t")]
[JsonDerivedType(typeof(HeaderRecord), "raid")]
[JsonDerivedType(typeof(SpawnRecord), "spawn")]
[JsonDerivedType(typeof(LayersRecord), "layers")]
[JsonDerivedType(typeof(DecisionRecord), "bot")]
[JsonDerivedType(typeof(LeaseRecord), "lease")]
[JsonDerivedType(typeof(BotEndRecord), "gone")]
[JsonDerivedType(typeof(BrainRecord), "brain")]
[JsonDerivedType(typeof(PathFailRecord), "path")]
[JsonDerivedType(typeof(KnowledgeRecord), "enemy")]
[JsonDerivedType(typeof(PerfRecord), "perf")]
[JsonDerivedType(typeof(StallRecord), "stall")]
[JsonDerivedType(typeof(CharacterRecord), "character")]
[JsonDerivedType(typeof(ProfileRecord), "profile")]
[JsonDerivedType(typeof(TreatmentRecord), "treatment")]
[JsonDerivedType(typeof(FirstShotRecord), "firstShot")]
[JsonDerivedType(typeof(LootRecord), "loot")]
[JsonDerivedType(typeof(PlayerRecord), "player")]
[JsonDerivedType(typeof(SquadRecord), "squad")]
[JsonDerivedType(typeof(ShotRecord), "shot")]
[JsonDerivedType(typeof(PlaceRecord), "place")]
[JsonDerivedType(typeof(AreaRecord), "area")]
[JsonDerivedType(typeof(NoteRecord), "note")]
[JsonDerivedType(typeof(EndRecord), "end")]
public abstract record BlackboxRecord(float Time);

public sealed record HeaderRecord(
    float Time, int Format, string Version, string GameBuild, string Map, RaidRole Role, DateTime Started,
    string Modules, EngineSettings Settings) : BlackboxRecord(Time)
{
    public const int CurrentFormat = 1;
}

/// <param name="Body">The game's own number of this bot, which causes of death name.</param>
/// <param name="Name">What the game calls this bot, in Latin letters.</param>
public sealed record SpawnRecord(float Time, int Bot, string Type, bool Protected, int Body = 0, string? Name = null) : BlackboxRecord(Time);

/// <summary>The native behaviours of one bot type. Written once per type.</summary>
public sealed record LayersRecord(float Time, string Type, IReadOnlyList<NativeLayer> Layers) : BlackboxRecord(Time);

public readonly record struct NativeLayer(string Name, int Priority);

/// <summary>One evaluation: the inputs, then what the engine decided.</summary>
public sealed record DecisionRecord(
    float Time, BotSnapshot In, IReadOnlyList<ActivityRequest>? Requests, BotTier Tier, LeaseChange Change,
    ModuleId? Owner, string? Reason) : BlackboxRecord(Time);

/// <summary>A lease that ended for a reason the engine did not decide.</summary>
public sealed record LeaseRecord(float Time, int Bot, ModuleId Owner, string Reason) : BlackboxRecord(Time);

public sealed record BotEndRecord(float Time, int Bot, string Reason, string? Cause = null) : BlackboxRecord(Time);

/// <summary>The game replaced this bot's brain.</summary>
public sealed record BrainRecord(float Time, int Bot) : BlackboxRecord(Time);

/// <param name="End">Where the part of the path that Unity did find stops.</param>
/// <param name="Door">State of the door closest to that end; null when none is near.</param>
/// <param name="DoorDistance">Metres from that end to the door.</param>
public sealed record PathFailRecord(
    float Time, Vec3 From, Vec3 To, string Unity, float ShortBy, bool FromOnMesh, bool ToOnMesh,
    int Bot = 0, Vec3? End = null, string? Door = null, float DoorDistance = 0,
    int Parts = 0, bool Reached = false) : BlackboxRecord(Time);

/// <summary>What a bot knows about its current target, next to the truth.</summary>
/// <param name="Sight">The game's own word: Visible, Sence, GreenSence or NotVisible.</param>
/// <param name="SinceOwn">Seconds since the bot itself saw the target; -1 for never.</param>
/// <param name="SinceGroup">Seconds since anybody in the bot's group saw it; a large number for never.</param>
/// <param name="Believed">Where the bot thinks the target is.</param>
/// <param name="Real">Where the target really is.</param>
/// <param name="Blocked">First thing between the eyes of the bot and a near person it does not see: name, layer, material.</param>
public sealed record KnowledgeRecord(
    float Time, int Bot, int Enemy, bool Human, string Sight, bool SeenItself, float SinceOwn, float SinceGroup,
    Vec3 Believed, Vec3 Real, string? Decision, string? Blocked = null) : BlackboxRecord(Time);

/// <summary>Averages since the previous record of this kind. The path numbers are totals.</summary>
public sealed record PerfRecord(
    float Time, int Bots, int High, int Medium, int Low, int Dormant, double FrameMs, double OutriderMs,
    double BrainsMs, int Backlog, long Dropped, int Paths = 0, int FailedPaths = 0, int SkippedPaths = 0,
    double PathsMs = 0, int Asleep = 0) : BlackboxRecord(Time);

/// <summary>One frame that took long enough to notice, and where its time went.</summary>
/// <param name="BrainsMs">All native bot brains, including the path searches they start.</param>
/// <param name="PathsMs">Native path searches, without Outrider's own check of failed ones.</param>
/// <param name="PathBots">How many different bots searched for a path in this frame.</param>
/// <param name="GameCollections">Garbage collections by the game in this frame.</param>
/// <param name="ModCollections">Garbage collections by the mod loader's runtime, which Outrider shares, in this frame.</param>
public sealed record StallRecord(
    float Time, double FrameMs, double BrainsMs, double PathsMs, double OutriderMs, int Paths, int FailedPaths,
    int PathBots, int GameCollections, int ModCollections, int SkippedPaths = 0) : BlackboxRecord(Time);

/// <summary>How a bot was made: its preferences, and its skill if Outrider changes it.</summary>
/// <param name="Before">The game's own values before Outrider multiplied them.</param>
/// <param name="After">The same values read back afterwards.</param>
public sealed record CharacterRecord(
    float Time, int Bot, string Profile, float Aggression, float Courage, float Composure, float Persistence,
    Skill? Skill, SkillValues? Before, SkillValues? After, SkillLevel? Level = null, bool Headset = false, float Zoom = 1) : BlackboxRecord(Time);

/// <summary>What the game gave a bot when it appeared.</summary>
/// <param name="Difficulty">The game's own word, such as hard.</param>
/// <param name="Gear">What it wears and carries, by the slot of the game.</param>
/// <param name="Skills">Its character skills above zero, such as Endurance, highest first.</param>
public sealed record ProfileRecord(
    float Time, int Bot, int Level, string? Difficulty, IReadOnlyList<GearItem> Gear, IReadOnlyList<GameSkill> Skills) : BlackboxRecord(Time);

public readonly record struct GearItem(string Slot, string Name);

public readonly record struct GameSkill(string Name, int Level);

/// <summary>Values the game uses for one bot.</summary>
public readonly record struct SkillValues(float SightGain, float AimSpeed, float Spread, float SightRange, float HearingRange);

/// <summary>How long a bot took to shoot at an enemy it had not shot at before.</summary>
/// <param name="ToClear">Seconds from seeing the enemy until nothing stood in the line of fire.</param>
/// <param name="ToShot">Seconds from then until the trigger, aiming included.</param>
/// <param name="Decision">What the bot was doing when the line became clear; null while a module held it.</param>
/// <param name="Held">A module held the bot when it shot.</param>
public sealed record FirstShotRecord(float Time, int Bot, int Enemy, float ToClear, float ToShot, string? Decision, bool Held) : BlackboxRecord(Time);

/// <summary>One treatment, by the game or while Outrider held the bot.</summary>
/// <param name="Resource">Points left in the item, or 0 when it has none.</param>
/// <param name="Hit">The bot was hit during the treatment.</param>
public sealed record TreatmentRecord(
    float Time, int Bot, bool Held, string Kind, string Item, string Part, float Seconds, float Health, float HealthAfter,
    float PartHealth, float PartHealthAfter, bool Bleeding, bool BleedingAfter, float Resource, float ResourceAfter, bool Hit) : BlackboxRecord(Time)
{
    /// <summary>A used up part of the item counts too: with several bleedings, one treatment stops only one of them.</summary>
    public bool Helped => HealthAfter > Health + 0.005f || PartHealthAfter > PartHealth + 0.01f || (Bleeding && !BleedingAfter) || ResourceAfter < Resource;
}

/// <summary>What one visit to a body or a loot point changed in a bot's belongings.</summary>
/// <param name="Value">In roubles, by the game's own prices.</param>
public sealed record LootRecord(
    float Time, int Bot, bool Held, string Kind, float Seconds, int Items, int ItemsAfter, float Value, float ValueAfter, bool NewWeapon) : BlackboxRecord(Time)
{
    /// <summary>Swaps can leave the number of items the same.</summary>
    public bool Took => ItemsAfter > Items || NewWeapon || ValueAfter > Value + 1;
}

/// <summary>Where a person was.</summary>
/// <param name="You">The person at the machine that made the recording.</param>
/// <param name="Name">Only in the first record of each person.</param>
public sealed record PlayerRecord(float Time, int Player, bool You, Vec3 Position, string? Name = null) : BlackboxRecord(Time);

/// <summary>A bot follows another one from now on.</summary>
/// <param name="Leader">0 when it follows nobody any more.</param>
public sealed record SquadRecord(float Time, int Bot, int Leader) : BlackboxRecord(Time);

/// <summary>Somebody shot. A burst gives a few of these.</summary>
/// <param name="Body">The game's number of the shooter: <see cref="SpawnRecord.Body"/> or <see cref="PlayerRecord.Player"/>.</param>
/// <param name="Yaw">Direction in degrees, clockwise from +Z.</param>
/// <param name="Reach">Metres to the first wall or ground, seen from above.</param>
public sealed record ShotRecord(float Time, int Body, Vec3 Position, float Yaw, float Reach) : BlackboxRecord(Time);

/// <summary>A place worth showing on a map.</summary>
public sealed record PlaceRecord(float Time, string Kind, string Name, Vec3 Position) : BlackboxRecord(Time);

/// <summary>Dangerous ground: "mines" or "snipers".</summary>
/// <param name="Outline">X and z of its corners, one after another.</param>
public sealed record AreaRecord(float Time, string Kind, float[] Outline) : BlackboxRecord(Time);

public sealed record NoteRecord(float Time, string Text) : BlackboxRecord(Time);

public sealed record EndRecord(float Time, string Reason, long Dropped, bool Truncated) : BlackboxRecord(Time);

public static class RecordJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter(), new ShortFloatConverter() },
    };

    /// <summary>Two decimals are enough for metres and seconds, and keep files small.</summary>
    private sealed class ShortFloatConverter : JsonConverter<float>
    {
        public override float Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.GetSingle();

        public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(float.IsFinite(value) ? Math.Round((decimal)Math.Clamp(value, -1e9f, 1e9f), 2) : -1);
    }
}
