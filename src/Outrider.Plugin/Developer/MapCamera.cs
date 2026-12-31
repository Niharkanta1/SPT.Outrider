using System.Diagnostics;
using System.Text.Json;
using BepInEx.Logging;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Koenigz.PerfectCulling;
using Koenigz.PerfectCulling.EFT;
using Outrider.Core;
using Outrider.Core.Recording;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outrider.Plugin;

/// <summary>
/// Photographs the whole map from above with a camera of its own: once from outside, and once per floor with everything
/// above that floor cut away. One tile per frame. Everything it changes is put back, also after an error.
/// The game draws the plain colours of all surfaces before it lights them, and the pictures are made from those colours.
/// Unity does that only for cameras with perspective, so this one looks from very far away through a very narrow angle.
/// </summary>
internal sealed class MapCamera(string map, Func<IEnumerable<Vec3>> walkable, ManualLogSource log)
{
    private const int TilePixels = 1024;
    private const int MostTiles = 4;
    private const int MostFloors = 12;
    private const float Margin = 50;

    /// <summary>Above heads and tables, below most ceilings.</summary>
    private const float CutAbove = 2.1f;
    private const float Above = 200;

    /// <summary>Distance of the camera in widths of a tile. Walls lean by less than two degrees.</summary>
    private const float Away = 15;

    /// <summary>Drawn this much larger, then made smaller, against jagged edges.</summary>
    private const int Finer = 2;
    private const int Quality = 65;
    private const string WaterFile = "water.heights.gz";

    /// <summary>Metres between two looks at the heights, and at the walls of a floor.</summary>
    private const float HeightCell = 0.6f;
    private const float WallCell = 0.3f;
    private const float WallReach = 0.14f;
    private const float KneeHigh = 0.5f;
    private const float ChestHigh = 1.4f;

    /// <summary>Time for measuring in one frame.</summary>
    private const double MostMilliseconds = 25;
    private static readonly string[] HiddenLayers = ["Player", "Deadbody", "UI"];

    private readonly List<(Renderer Renderer, bool Enabled, bool Off, ShadowCastingMode Mode)> _shown = [];
    private readonly HashSet<IntPtr> _seen = [];
    private readonly List<PerfectCullingCamera> _cullers = [];
    private readonly List<MapImage> _images = [];
    private IEnumerator<bool>? _work;
    private Camera? _camera;
    private RenderTexture? _target;
    private RenderTexture? _colours;
    private RenderTexture? _directions;
    private Texture2D? _colourTile;
    private Texture2D? _directionTile;
    private float[] _below = [];
    private byte[] _outside = [];
    private MapHeights? _heights;
    private int _planWide;
    private int _planHigh;
    private int _shaded;
    private Vec3[] _places = [];
    private FloorFinder? _finder;
    private MapCells _cells;
    private Texture2D? _picture;
    private Il2CppStructArray<byte>? _pixels;
    private CommandBuffer? _copy;
    private readonly List<(Terrain Ground, float Trees, bool On, bool Drawn, bool Foliage)> _grounds = [];
    private bool _switchers;
    private bool _changed;

    public void Toggle()
    {
        if (_work is not null)
        {
            Close();
            log.LogInfo("[Map] Stopped.");
            return;
        }

        _images.Clear();
        _work = Work().GetEnumerator();
    }

    public void EveryFrame()
    {
        if (_work is null)
        {
            return;
        }

        try
        {
            if (!_work.MoveNext())
            {
                Close();
            }
        }
        catch (Exception error)
        {
            log.LogError($"[Map] No pictures: {error}");
            Close();
        }
    }

    public void Close()
    {
        _work = null;
        try
        {
            Restore();
        }
        catch (Exception error)
        {
            log.LogWarning($"[Map] Not everything was put back: {error.Message}");
        }
    }

    private IEnumerable<bool> Work()
    {
        long start = Stopwatch.GetTimestamp();
        (MapFrame frame, float low, float high, IReadOnlyList<float> floors) = Measure();
        log.LogInfo(FormattableString.Invariant($"[Map] {map}: {frame.Width:F0} x {frame.Height:F0} m, floors at {string.Join(", ", floors.Select(floor => floor.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)))}. Stand still."));
        yield return true;

        Prepare(frame);
        log.LogInfo($"[Map] {_shown.Count} hidden objects are shown for the pictures.");

        // The game may need some frames to load what was hidden.
        for (int i = 0; i < 30; i++)
        {
            yield return true;
        }

        _cells = MapCells.Over(frame, HeightCell);
        float street = _places.Select(place => place.Y).Order().ElementAt(_places.Length / 2);
        MapHeights? outside = null;
        string folder = Directory.CreateDirectory(Path.Combine(OutputFolder.Root, "maps", MapPicture.Folder(map))).FullName;
        float gain = 0;
        foreach (float? floor in floors.Select(height => (float?)height).Prepend(null))
        {
            float top = floor + CutAbove ?? high + Above;
            _pixels!.AsSpan().Clear();
            _heights = new MapHeights(_cells, low - 50);
            foreach (bool _ in MeasureHeights(_heights, top, low - 50, outside))
            {
                yield return true;
            }

            if (floor is null)
            {
                outside = _heights;
                log.LogInfo(FormattableString.Invariant($"[Map] Heights measured after {Stopwatch.GetElapsedTime(start).TotalSeconds:F0} s; {_heights.Agreement(_places):P0} of the places where bots stand lie under open sky at the right height."));
            }

            for (int tile = 0; tile < frame.Tiles; tile++)
            {
                Take(frame, tile, floor ?? street, top, top - low + 50, floor is null ? 0 : gain);
                yield return true;
            }

            gain = gain > 0 ? gain : MapLight.Gain(_pixels.AsSpan());
            float drawn = MapLight.Finish(_pixels.AsSpan(), gain, _outside);
            _outside = floor is null ? _pixels.AsSpan().ToArray() : _outside;
            _picture!.LoadRawTextureData(_pixels);
            yield return true;

            string file = floor is { } level ? FormattableString.Invariant($"floor{level:F0}.jpg") : "outside.jpg";
            byte[] bytes = ImageConversion.EncodeToJPG(_picture, Quality);
            File.WriteAllBytes(Path.Combine(folder, file), bytes);
            yield return true;

            string heights = Path.ChangeExtension(file, ".heights.gz");
            _heights.Save(Path.Combine(folder, heights));
            string? walls = null;
            if (floor is { } ground)
            {
                var plan = new MapWalls(MapCells.Over(frame, WallCell));
                foreach (bool _ in MeasureWalls(plan, ground))
                {
                    yield return true;
                }

                walls = Path.ChangeExtension(file, ".walls.gz");
                plan.Save(Path.Combine(folder, walls));
                _planWide = plan.Cells.Wide;
                _planHigh = plan.Cells.High;
            }

            _images.Add(new MapImage(file, floor, heights, Walls: walls));
            log.LogInfo($"[Map] {file}: {bytes.Length / 1024} KB, {drawn:P0} drawn, {gain:F1} times brighter, drawing method {_camera!.actualRenderingPath}.");
            yield return true;
        }

        var water = new MapHeights(_cells, low - 50);
        using IEnumerator<bool> search = MapWater.Measure(outside!, water, log).GetEnumerator();
        while (Next(search))
        {
            yield return true;
        }

        water.Save(Path.Combine(folder, WaterFile));
        var meta = new MapPicture(MapPicture.Folder(map), frame.MinX, frame.MinZ, frame.Width, frame.Height, _images, Shaded: _shaded > 0,
            _heights!.Lowest, MapHeights.Step, _cells.Wide, _cells.High, HeightCell, _planWide, _planHigh, WallCell, WaterFile, true, _finder!.Stacks() is { Count: > 0 } stacks ? stacks : null, FloorFinder.Cell);
        File.WriteAllText(Path.Combine(folder, MapPicture.FileName), JsonSerializer.Serialize(meta, RecordJson.Options));
        log.LogInfo($"[Map] {_shaded} tiles of floors shaded by height.");
        log.LogInfo(FormattableString.Invariant($"[Map] Done in {Stopwatch.GetElapsedTime(start).TotalSeconds:F0} s: {folder}"));
    }

    /// <summary>Pictures without water are better than none.</summary>
    private bool Next(IEnumerator<bool> search)
    {
        try
        {
            return search.MoveNext();
        }
        catch (Exception error)
        {
            log.LogWarning($"[Map] Water is missing: {error}");
            return false;
        }
    }

    /// <summary>The places where bots can stand tell how large the map is and which floors it has.</summary>
    private (MapFrame Frame, float Low, float High, IReadOnlyList<float> Floors) Measure()
    {
        Vec3[] places = _places = [.. walkable()];
        if (places.Length == 0)
        {
            throw new InvalidOperationException("no places for bots are known on this map");
        }

        FloorFinder finder = _finder = new FloorFinder();
        foreach (Vec3 place in places)
        {
            finder.Add(place);
        }

        MapFrame frame = MapFrame.Around(places.Min(p => p.X), places.Min(p => p.Z), places.Max(p => p.X), places.Max(p => p.Z), Margin, TilePixels, MostTiles);
        return (frame, places.Min(p => p.Y), places.Max(p => p.Y), finder.Find(MostFloors, Comfort.Common.Singleton<EFT.GameWorld>.Instance.MainPlayer is { } player && player != null ? BotHandle.ToCore(player.Position) : null));
    }

    private void Prepare(MapFrame frame)
    {
        _changed = true;
        _switchers = ScreenDistanceSwitcher.AllowRuntimeUpdate;
        ScreenDistanceSwitcher.AllowRuntimeUpdate = false;
        foreach (PerfectCullingCamera culler in UnityEngine.Object.FindObjectsByType<PerfectCullingCamera>(FindObjectsSortMode.None))
        {
            if (culler.enabled)
            {
                culler.enabled = false;
                _cullers.Add(culler);
            }
        }

        if (PerfectCullingCrossSceneGroup.AllCrossGroups is { } groups)
        {
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] is not { } group || group == null || group.bakeGroups is not { } parts)
                {
                    continue;
                }

                foreach (PerfectCullingBakeGroup part in parts)
                {
                    if (part?.renderers is not { } renderers)
                    {
                        continue;
                    }

                    foreach (Renderer renderer in renderers)
                    {
                        Show(renderer);
                    }
                }
            }
        }

        foreach (DisablerCullingObject room in UnityEngine.Object.FindObjectsByType<DisablerCullingObject>(FindObjectsSortMode.None))
        {
            if (room.ComponentsToTurnOff is not { } components)
            {
                continue;
            }

            for (int i = 0; i < components.Count; i++)
            {
                if (components[i] is { } component && component != null && component.TryCast<Renderer>() is { } renderer)
                {
                    Show(renderer);
                }
            }
        }

        // The game stops drawing ground far from the player.
        Terrain[] grounds = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        bool painted = false;
        foreach (Terrain ground in grounds)
        {
            painted |= ground != null && ground.gameObject.activeInHierarchy && IsPainted(ground);
        }

        foreach (Terrain ground in grounds)
        {
            if (ground == null)
            {
                continue;
            }

            log.LogInfo($"[Map] Ground {ground.name}: there {ground.gameObject.activeInHierarchy}, on {ground.enabled}, drawn {ground.drawHeightmap}, trees {ground.drawTreesAndFoliage}, by {(ground.materialTemplate is { } material && material != null ? material.shader.name : "nothing of its own")}.");
            if (painted && !ground.enabled && !IsPainted(ground))
            {
                // A second, plain white ground in the same place, for grass and bots. The game never shows it.
                continue;
            }

            _grounds.Add((ground, ground.treeDistance, ground.enabled, ground.drawHeightmap, ground.drawTreesAndFoliage));
            ground.treeDistance = 100000;
            ground.enabled = true;
            ground.drawHeightmap = true;
            ground.drawTreesAndFoliage = true;
        }

        _target = new RenderTexture(TilePixels * Finer, TilePixels * Finer, 24, RenderTextureFormat.ARGB32);
        _target.Create();
        _colours = new RenderTexture(TilePixels, TilePixels, 0, RenderTextureFormat.ARGB32);
        _colours.Create();
        _directions = new RenderTexture(TilePixels, TilePixels, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        _directions.Create();
        _below = new float[TilePixels * TilePixels];
        _outside = [];
        _shaded = 0;
        _colourTile = new Texture2D(TilePixels, TilePixels, TextureFormat.RGBA32, false);
        _directionTile = new Texture2D(TilePixels, TilePixels, TextureFormat.RGBA32, false, true);
        _picture = new Texture2D(frame.Columns * TilePixels, frame.Rows * TilePixels, TextureFormat.RGB24, false);
        _pixels = new Il2CppStructArray<byte>(frame.Tiles * TilePixels * TilePixels * 3);
        _copy = new CommandBuffer { name = "Outrider map" };
        _copy.Blit(new RenderTargetIdentifier(BuiltinRenderTextureType.GBuffer0), new RenderTargetIdentifier(_colours));
        _copy.Blit(new RenderTargetIdentifier(BuiltinRenderTextureType.GBuffer2), new RenderTargetIdentifier(_directions));
        var holder = new GameObject("Outrider map camera") { hideFlags = HideFlags.HideAndDontSave };
        _camera = holder.AddComponent<Camera>();
        _camera.enabled = false;
        _camera.orthographic = false;
        _camera.fieldOfView = 2 * Mathf.Atan(0.5f / Away) * Mathf.Rad2Deg;
        _camera.aspect = 1;
        _camera.useOcclusionCulling = false;
        _camera.allowHDR = false;
        _camera.renderingPath = RenderingPath.DeferredShading;
        _camera.clearFlags = CameraClearFlags.SolidColor;
        _camera.backgroundColor = new Color(0.07f, 0.07f, 0.07f, 1);
        _camera.cullingMask = (Camera.main is { } main && main != null ? main.cullingMask : -1) & ~LayerMask.GetMask(HiddenLayers);
        _camera.targetTexture = _target;
        _camera.AddCommandBuffer(CameraEvent.AfterGBuffer, _copy);
        holder.transform.rotation = Quaternion.Euler(90, 0, 0);
    }

    private void Show(Renderer renderer)
    {
        if (renderer == null || !_seen.Add(renderer.Pointer))
        {
            return;
        }

        (bool enabled, bool off, ShadowCastingMode mode) = (renderer.enabled, renderer.forceRenderingOff, renderer.shadowCastingMode);
        if (enabled && !off && mode != ShadowCastingMode.ShadowsOnly)
        {
            return;
        }

        _shown.Add((renderer, enabled, off, mode));
        renderer.enabled = true;
        renderer.forceRenderingOff = false;
        if (mode == ShadowCastingMode.ShadowsOnly)
        {
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }
    }

    /// <summary>Without shadows or fog, only while this one tile is drawn, so the player's view does not change.</summary>
    /// <param name="level">Height at which the picture fits exactly. What lies 10 m above or below is moved by less than half a metre.</param>
    /// <param name="gain">For floors: how much brighter the picture gets. 0 for the picture from outside.</param>
    private void Take(MapFrame frame, int tile, float level, float top, float depth, float gain)
    {
        (float x, float z) = frame.Middle(tile);
        _camera!.transform.position = new Vector3(x, level + frame.TileMetres * Away, z);

        // Everything above the cut is nearer than the camera can see.
        _camera.nearClipPlane = Math.Max(1, level + frame.TileMetres * Away - top);
        _camera.farClipPlane = _camera.nearClipPlane + depth;
        (ShadowQuality shadows, float bias, bool fog) = (QualitySettings.shadows, QualitySettings.lodBias, RenderSettings.fog);
        RenderTexture? active = RenderTexture.active;
        try
        {
            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.lodBias = 50;
            RenderSettings.fog = false;
            _camera.Render();
            Read(_colours!, _colourTile!);
            Read(_directions!, _directionTile!);
        }
        finally
        {
            RenderTexture.active = active;
            QualitySettings.shadows = shadows;
            QualitySettings.lodBias = bias;
            RenderSettings.fog = fog;
        }

        MapLight.Place(_colourTile!.GetRawTextureData().AsSpan(), _directionTile!.GetRawTextureData().AsSpan(), TilePixels,
            _pixels!.AsSpan(), frame.Columns * TilePixels, tile % frame.Columns * TilePixels, tile / frame.Columns * TilePixels);
        if (gain > 0)
        {
            ReadHeights(frame, tile, top - CutAbove);
            MapLevels.Apply(_below, TilePixels, _pixels!.AsSpan(), frame.Columns * TilePixels, tile % frame.Columns * TilePixels, tile / frame.Columns * TilePixels, gain);
            _shaded++;
        }
    }

    /// <summary>How far below the floor each pixel of the tile lies.</summary>
    private void ReadHeights(MapFrame frame, int tile, float floor)
    {
        float metres = frame.TileMetres / TilePixels, left = frame.MinX + (tile % frame.Columns * frame.TileMetres), bottom = frame.MinZ + (tile / frame.Columns * frame.TileMetres);
        for (int y = 0, i = 0; y < TilePixels; y++)
        {
            for (int x = 0; x < TilePixels; x++, i++)
            {
                int cell = _cells.At(left + ((x + 0.5f) * metres), bottom + ((y + 0.5f) * metres));
                _below[i] = cell >= 0 && _heights![cell] is { } height ? floor - height : 1000;
            }
        }
    }

    /// <summary>
    /// Looks straight down in every cell. The game's own collision is used, because it knows every roof and floor; the depth that the
    /// graphics card offers at this moment is another picture.
    /// </summary>
    /// <param name="outside">What the look from the sky found. Where that lies below the cut, a floor looks the same.</param>
    private static IEnumerable<bool> MeasureHeights(MapHeights heights, float top, float bottom, MapHeights? outside)
    {
        int mask = SolidMask();
        long start = Stopwatch.GetTimestamp();
        for (int cell = 0; cell < heights.Cells.Count; cell++)
        {
            if (outside is not null && (outside[cell] is not { } open || open < top))
            {
                heights[cell] = outside[cell];
                continue;
            }

            (float x, float z) = heights.Cells.Middle(cell);
            if (Physics.Raycast(new Vector3(x, top, z), Vector3.down, out RaycastHit hit, top - bottom, mask, QueryTriggerInteraction.Ignore))
            {
                heights[cell] = top - hit.distance;
            }

            if (cell % 256 == 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds > MostMilliseconds)
            {
                yield return true;
                start = Stopwatch.GetTimestamp();
            }
        }
    }

    /// <summary>Feels for walls, counters and doors around the places where bots can stand on this floor.</summary>
    private IEnumerable<bool> MeasureWalls(MapWalls walls, float floor)
    {
        int mask = SolidMask(), doors = 1 << LayersMaskController.DoorLayer;
        var counts = new int[5];
        List<int> cells = walls.Near(_places, floor);
        yield return true;
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < cells.Count; i++)
        {
            (float x, float z) = walls.Cells.Middle(cells[i]);
            var chest = new Vector3(x, floor + ChestHigh, z);
            byte found = Physics.CheckSphere(chest, WallReach, doors, QueryTriggerInteraction.Ignore) ? MapWalls.Door
                : Physics.CheckSphere(chest, WallReach, mask, QueryTriggerInteraction.Ignore) ? MapWalls.Tall
                : Physics.CheckSphere(new Vector3(x, floor + KneeHigh, z), WallReach, mask, QueryTriggerInteraction.Ignore) ? MapWalls.Low
                : MapWalls.Free;
            walls[cells[i]] = found;
            counts[found]++;
            if (i % 256 == 0 && Stopwatch.GetElapsedTime(start).TotalMilliseconds > MostMilliseconds)
            {
                yield return true;
                start = Stopwatch.GetTimestamp();
            }
        }

        log.LogInfo(FormattableString.Invariant($"[Map] Floor {floor:F1}: {cells.Count} cells, free {counts[MapWalls.Free]}, low {counts[MapWalls.Low]}, wall {counts[MapWalls.Tall]}, door {counts[MapWalls.Door]}."));
    }

    /// <summary>The ground that players see has a shader of its own; the spare one has Unity's usual one.</summary>
    private static bool IsPainted(Terrain ground) =>
        ground.materialTemplate is { } material && material != null && material.shader.name.StartsWith("MicroSplat", StringComparison.Ordinal);

    private static int SolidMask() => LayersMaskController.HighPolyWithTerrainNoGrassMask.value & ~(1 << LayersMaskController.DoorLayer);

    private static void Read(RenderTexture from, Texture2D to)
    {
        RenderTexture.active = from;
        to.ReadPixels(new Rect(0, 0, TilePixels, TilePixels), 0, 0, false);
    }

    private void Restore()
    {
        if (!_changed)
        {
            return;
        }

        _changed = false;
        foreach ((Renderer renderer, bool enabled, bool off, ShadowCastingMode mode) in _shown)
        {
            if (renderer != null)
            {
                renderer.enabled = enabled;
                renderer.forceRenderingOff = off;
                renderer.shadowCastingMode = mode;
            }
        }

        _shown.Clear();
        _seen.Clear();
        ScreenDistanceSwitcher.AllowRuntimeUpdate = _switchers;
        foreach (PerfectCullingCamera culler in _cullers)
        {
            if (culler != null)
            {
                culler.enabled = true;
            }
        }

        _cullers.Clear();
        if (_camera != null)
        {
            _camera.targetTexture = null;
            UnityEngine.Object.Destroy(_camera.gameObject);
        }

        foreach ((Terrain ground, float trees, bool on, bool drawn, bool foliage) in _grounds)
        {
            if (ground != null)
            {
                ground.treeDistance = trees;
                ground.enabled = on;
                ground.drawHeightmap = drawn;
                ground.drawTreesAndFoliage = foliage;
            }
        }

        _grounds.Clear();
        foreach (RenderTexture? texture in new[] { _target, _colours, _directions })
        {
            if (texture != null)
            {
                texture.Release();
                UnityEngine.Object.Destroy(texture);
            }
        }

        foreach (Texture2D? texture in new[] { _colourTile, _directionTile, _picture })
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
            }
        }

        _copy?.Dispose();
        (_camera, _target, _colours, _directions, _colourTile, _directionTile, _picture, _pixels, _copy) = (null, null, null, null, null, null, null, null, null);
        (_below, _outside, _heights, _places, _finder) = ([], [], null, [], null);
    }
}
