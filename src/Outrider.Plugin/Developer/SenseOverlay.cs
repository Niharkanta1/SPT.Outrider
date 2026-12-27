using System.Diagnostics;
using BepInEx.Logging;
using Comfort.Common;
using EFT;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using Outrider.Core;
using UnityEngine;

namespace Outrider.Plugin;

/// <summary>
/// Shows on the screen how far the bots near the person at this machine see and hear. For testing only.
/// It reads bots and never changes them. Not on a Fika client or a headless.
/// </summary>
internal sealed class SenseOverlay(PluginSettings settings, RaidRole role, Dictionary<int, BotHandle> bots, ManualLogSource log)
{
    private const float UpdateInterval = 0.2f;
    private const int Rays = 90;
    private const int CirclePoints = 48;

    /// <summary>Larger circles are only written, because nobody can see them as circles.</summary>
    private const float LargestCircle = 150;
    private const float AboveGround = 0.15f;
    private static readonly Color CalmColor = new(0.3f, 1, 0.4f, 0.8f);
    private static readonly Color KnowsColor = new(1, 0.9f, 0.2f, 0.8f);
    private static readonly Color SensesColor = new(1, 0.55f, 0.1f, 0.9f);
    private static readonly Color SeesColor = new(1, 0.15f, 0.15f, 1);
    private static readonly Color StepColor = new(0.3f, 0.7f, 1, 0.7f);
    private static readonly Color ShotColor = new(0.8f, 0.5f, 1, 0.6f);

    private readonly Dictionary<int, Shapes> _shapes = [];
    private readonly List<int> _gone = [];
    private readonly Vector3[] _directions = Enumerable.Range(0, Rays)
        .Select(i => new Vector3(MathF.Cos(i * MathF.Tau / Rays), 0, MathF.Sin(i * MathF.Tau / Rays))).ToArray();

    private GlobalEventDispatcher? _sounds;
    private GlobalEventDispatcher.SoundDelegate? _listener;
    private Material? _material;
    private SenseLabels? _labels;
    private float _now;
    private int _you;
    private float? _step;
    private float? _shot;
    private bool _broken;
    private double _milliseconds;
    private long _frames;

    /// <summary>For the report: the frames it was on, and what it cost in each.</summary>
    public (long Frames, double MsPerFrame) Use => (_frames, _frames == 0 ? 0 : _milliseconds / _frames);

    public void EveryFrame(float now)
    {
        _now = now;
        bool wanted = settings.ShowSenses.Value && !_broken && role.RunsAi() && role != RaidRole.Headless;
        if (!wanted && _shapes.Count == 0 && _listener is null)
        {
            return;
        }

        long start = Stopwatch.GetTimestamp();
        try
        {
            if (wanted && Singleton<GameWorld>.Instance.MainPlayer is { } you && you != null && you.HealthController is { IsAlive: true })
            {
                Listen();
                Show(you);
                _frames++;
            }
            else
            {
                Hide();
            }
        }
        catch (Exception error)
        {
            _broken = true;
            log.LogError($"[Senses] The view of senses is off for this raid. {error}");
            Close();
        }

        _milliseconds += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>Takes everything off the screen.</summary>
    public void Close()
    {
        try
        {
            Hide();
        }
        catch (Exception error)
        {
            log.LogWarning($"[Senses] Not everything was removed: {error.Message}");
        }
    }

    private void Show(Player you)
    {
        Vector3 here = you.Position;
        _you = you.Id;
        float range = settings.SenseRange.Value;
        foreach (BotHandle bot in bots.Values)
        {
            if (!bot.IsAlive() || Vector3.Distance(bot.Position(), here) > range)
            {
                continue;
            }

            if (!_shapes.TryGetValue(bot.Id, out Shapes? shapes))
            {
                _shapes.Add(bot.Id, shapes = new Shapes(Material()));
            }

            shapes.SeenAt = _now;
            shapes.Place(bot.Position());
            if (_now >= shapes.NextUpdate)
            {
                // Bots that come into range together are spread over the frames.
                shapes.NextUpdate = _now + UpdateInterval + (bot.Id % 5 * 0.01f);
                Update(bot, shapes, you, here);
            }
        }

        foreach ((int id, Shapes shapes) in _shapes)
        {
            if (shapes.SeenAt != _now)
            {
                shapes.Destroy();
                _gone.Add(id);
            }
        }

        foreach (int id in _gone)
        {
            _shapes.Remove(id);
        }

        _gone.Clear();
        Labels().Texts = _shapes.Values;
    }

    private void Update(BotHandle bot, Shapes shapes, Player you, Vector3 here)
    {
        if (bot.ReadSenses(you) is not { } senses)
        {
            return;
        }

        Color color = senses.You switch
        {
            Awareness.Sees => SeesColor,
            Awareness.Senses => SensesColor,
            Awareness.Knows => KnowsColor,
            _ => CalmColor,
        };
        DrawSight(bot, shapes, senses, color);
        shapes.Step.Circle(_step is { } step ? SenseView.HearingRange(senses, step, false) : 0, StepColor);
        shapes.Shot.Circle(_shot is { } shot ? SenseView.HearingRange(senses, shot, true) : 0, ShotColor);
        shapes.ToYou.Between(bot.HeadPoint(), here + Vector3.up, senses.You >= Awareness.Senses, color);
        shapes.Senses = senses;
        shapes.Color = color;
        shapes.Text = SenseView.Describe(new SenseCard(bot.Id, bot.BotType, Vector3.Distance(bot.Position(), here), senses, _step, _shot,
            shapes.HeardAt is { } heard ? _now - heard : null, Doing(bot), bot.Health()));
    }

    /// <summary>
    /// The outline of what the bot could see at the height of its eyes. The game itself is asked which directions
    /// are inside the field of view; walls and ground cut it. Bushes are not taken into account.
    /// </summary>
    private void DrawSight(BotHandle bot, Shapes shapes, SenseState senses, Color color)
    {
        Vector3 eyes = bot.HeadPoint();
        Vector3 feet = bot.Position() + (Vector3.up * AboveGround);
        shapes.Sight.Begin(Rays + 1, color);
        for (int i = 0; i <= Rays; i++)
        {
            Vector3 direction = _directions[i % Rays];
            float reach = bot.CouldSee(eyes + (direction * senses.Sight)) ? senses.Sight : senses.NearView;
            if (reach > 0 && Physics.Raycast(eyes, direction, out RaycastHit wall, reach, LayersMaskController.HighPolyWithTerrainMask.value))
            {
                reach = wall.distance;
            }

            shapes.Sight.Point(i, feet + (direction * reach));
        }
    }

    private static string Doing(BotHandle bot) => bot.Asleep ? "switched off (far away)"
        : bot.Mind.Lease is { } lease ? $"{lease.Owner}: {lease.Reason}"
        : $"game: {bot.Decision() ?? "-"}";

    private void Listen()
    {
        GlobalEventDispatcher dispatcher = Singleton<GlobalEventDispatcher>.Instance;
        if (_listener is not null && _sounds?.Pointer == dispatcher.Pointer)
        {
            return;
        }

        _listener ??= DelegateSupport.ConvertDelegate<GlobalEventDispatcher.SoundDelegate>(new Action<IPlayer, Vector3, float, AISoundType>(OnSound));
        dispatcher.add_OnSoundPlayed(_listener);
        _sounds = dispatcher;
    }

    /// <summary>Called by the game for every sound that bots may hear.</summary>
    private void OnSound(IPlayer source, Vector3 place, float power, AISoundType type)
    {
        try
        {
            if (source is null || source.Id != _you)
            {
                return;
            }

            bool gun = type != AISoundType.step;
            _step = gun ? _step : power;
            _shot = gun ? power : _shot;
            foreach ((int id, Shapes shapes) in _shapes)
            {
                if (bots.TryGetValue(id, out BotHandle? bot) && Vector3.Distance(bot.Position(), place) < SenseView.HearingRange(shapes.Senses, power, gun))
                {
                    shapes.HeardAt = _now;
                }
            }
        }
        catch (Exception error)
        {
            // Must not reach the game. The next frame turns the view off.
            _broken = true;
            log.LogError($"[Senses] Listening to sounds failed. {error}");
        }
    }

    private void Hide()
    {
        foreach (Shapes shapes in _shapes.Values)
        {
            shapes.Destroy();
        }

        _shapes.Clear();
        if (_labels != null)
        {
            UnityEngine.Object.Destroy(_labels.gameObject);
        }

        _labels = null;
        if (_material != null)
        {
            UnityEngine.Object.Destroy(_material);
        }

        _material = null;
        if (_listener is not null && _sounds is not null && Singleton<GlobalEventDispatcher>.Instantiated
            && Singleton<GlobalEventDispatcher>.Instance.Pointer == _sounds.Pointer)
        {
            _sounds.remove_OnSoundPlayed(_listener);
        }

        _listener = null;
        _sounds = null;
    }

    private Material Material()
    {
        if (_material != null)
        {
            return _material;
        }

        Shader? shader = new[] { "Hidden/Internal-Colored", "Sprites/Default", "GUI/Text Shader" }.Select(Shader.Find).FirstOrDefault(found => found != null);
        _material = new Material(shader ?? throw new InvalidOperationException("The game has no simple shader."));

        // Lines are drawn over everything, so that floors and walls do not hide them.
        _material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        _material.SetInt("_ZWrite", 0);
        _material.SetInt("_Cull", 0);
        _material.renderQueue = 4000;
        return _material;
    }

    private SenseLabels Labels()
    {
        if (_labels == null)
        {
            if (!ClassInjector.IsTypeRegisteredInIl2Cpp<SenseLabels>())
            {
                ClassInjector.RegisterTypeInIl2Cpp<SenseLabels>();
            }

            _labels = new GameObject("Outrider senses").AddComponent(Il2CppType.Of<SenseLabels>()).Cast<SenseLabels>();
        }

        return _labels;
    }

    /// <summary>The lines around one bot.</summary>
    internal sealed class Shapes(Material material)
    {
        public Outline Sight { get; } = new(material, 0.08f, true);

        public Outline Step { get; } = new(material, 0.06f, false);

        public Outline Shot { get; } = new(material, 0.06f, false);

        public Outline ToYou { get; } = new(material, 0.04f, true);

        public float SeenAt { get; set; }

        public float NextUpdate { get; set; }

        public float? HeardAt { get; set; }

        public SenseState Senses { get; set; }

        public Color Color { get; set; }

        public string Text { get; set; } = "";

        public Vector3 Top { get; private set; }

        public void Place(Vector3 feet)
        {
            Top = feet + (Vector3.up * 2.1f);
            Step.MoveTo(feet + (Vector3.up * AboveGround));
            Shot.MoveTo(feet + (Vector3.up * AboveGround));
        }

        public void Destroy()
        {
            Sight.Destroy();
            Step.Destroy();
            Shot.Destroy();
            ToYou.Destroy();
        }
    }

    /// <summary>One line in the world.</summary>
    internal sealed class Outline
    {
        private readonly GameObject _object;
        private readonly LineRenderer _line;
        private float _radius = -1;

        public Outline(Material material, float width, bool world)
        {
            _object = new GameObject("Outrider line");
            _line = _object.AddComponent(Il2CppType.Of<LineRenderer>()).Cast<LineRenderer>();
            _line.sharedMaterial = material;
            _line.useWorldSpace = world;
            _line.startWidth = _line.endWidth = width;
            _line.positionCount = 0;
        }

        public void Begin(int points, Color color)
        {
            _line.positionCount = points;
            _line.startColor = _line.endColor = color;
        }

        public void Point(int index, Vector3 place) => _line.SetPosition(index, place);

        public void MoveTo(Vector3 centre) => _object.transform.position = centre;

        /// <summary>Around the place set by <see cref="MoveTo"/>. Drawn again only when its size changes.</summary>
        public void Circle(float radius, Color color)
        {
            radius = radius > LargestCircle ? 0 : MathF.Round(radius, 1);
            if (radius == _radius)
            {
                return;
            }

            _radius = radius;
            Begin(radius > 0 ? CirclePoints + 1 : 0, color);
            for (int i = 0; radius > 0 && i <= CirclePoints; i++)
            {
                (float sin, float cos) = MathF.SinCos(i * MathF.Tau / CirclePoints);
                Point(i, new Vector3(cos * radius, 0, sin * radius));
            }
        }

        public void Between(Vector3 from, Vector3 to, bool visible, Color color)
        {
            Begin(visible ? 2 : 0, color);
            if (visible)
            {
                Point(0, from);
                Point(1, to);
            }
        }

        public void Destroy()
        {
            if (_object != null)
            {
                UnityEngine.Object.Destroy(_object);
            }
        }
    }
}

/// <summary>Writes the text over the bots. Exists only while the view of senses is on.</summary>
public sealed class SenseLabels(IntPtr pointer) : MonoBehaviour(pointer)
{
    private const float Width = 420;
    private const float Height = 84;
    private GUIStyle? _style;
    private bool _failed;

    [HideFromIl2Cpp]
    internal IReadOnlyCollection<SenseOverlay.Shapes> Texts { get; set; } = [];

    public void OnGUI()
    {
        if (_failed || Event.current.type != EventType.Repaint)
        {
            return;
        }

        try
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 13 };
            foreach (SenseOverlay.Shapes shapes in Texts)
            {
                Vector3 point = camera.WorldToViewportPoint(shapes.Top);
                if (point.z <= 0)
                {
                    continue;
                }

                // Viewport units do not depend on the resolution that upscaling renders at.
                var place = new Rect((point.x * Screen.width) - (Width / 2), ((1 - point.y) * Screen.height) - Height, Width, Height);
                GUI.color = Color.black;
                GUI.Label(new Rect(place.x + 1, place.y + 1, Width, Height), shapes.Text, _style);
                GUI.color = shapes.Color;
                GUI.Label(place, shapes.Text, _style);
            }

            GUI.color = Color.white;
        }
        catch (Exception error)
        {
            _failed = true;
            OutriderPlugin.Logger.LogError($"[Senses] The labels are off. {error}");
        }
    }
}
