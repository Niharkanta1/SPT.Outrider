using BepInEx.Logging;
using Outrider.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outrider.Plugin;

/// <summary>
/// Finds the surfaces of water for the map pictures, which show only solid things. All water of one height is drawn alone, as a plain
/// mask seen from above. Water planes usually reach far under the ground, so only what lies above the ground counts.
/// </summary>
internal static class MapWater
{
    private const int Pixels = 2048;
    private const int MostLevels = 16;

    /// <summary>Surfaces closer than this are drawn together.</summary>
    private const float SameLevel = 0.3f;
    private const int LooksPerFrame = 5000;

    /// <summary>Water in the shallows may lie this little below what the look from the sky hit.</summary>
    private const float Shallow = 0.05f;

    /// <param name="ground">Heights from the sky.</param>
    /// <param name="water">Gets the height of the water in each cell.</param>
    public static IEnumerable<bool> Measure(MapHeights ground, MapHeights water, ManualLogSource log)
    {
        var known = new Dictionary<IntPtr, bool>();
        var drawnOn = new Dictionary<IntPtr, bool>();
        var names = new SortedSet<string>();
        var found = new List<(Renderer Renderer, int Part, float Height)>();
        int layer = LayerMask.NameToLayer("Water");
        Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        yield return true;
        for (int i = 0; i < all.Length; i++)
        {
            if (i % LooksPerFrame == LooksPerFrame - 1)
            {
                yield return true;
            }

            Renderer renderer = all[i];
            if (renderer == null || renderer.sharedMaterials is not { } materials)
            {
                continue;
            }

            for (int part = 0; part < materials.Length; part++)
            {
                if (materials[part] is not { } material || material == null || material.shader is not { } shader || shader == null)
                {
                    continue;
                }

                if (!known.TryGetValue(shader.Pointer, out bool wet))
                {
                    known[shader.Pointer] = wet = shader.name.Contains("water", StringComparison.OrdinalIgnoreCase);
                    drawnOn.Add(shader.Pointer, shader.name.Contains("decal", StringComparison.OrdinalIgnoreCase) || shader.name.Contains("particle", StringComparison.OrdinalIgnoreCase));
                }

                // Puddles are only painted on the ground, and splashes are no surface.
                if (!drawnOn[shader.Pointer] && (wet || renderer.gameObject.layer == layer))
                {
                    names.Add($"{renderer.name} ({shader.name})");
                    found.Add((renderer, part, renderer.bounds.center.y));
                }
            }
        }

        log.LogInfo($"[Map] Water: {found.Count} surfaces among {all.Length} objects: {string.Join(", ", names.Take(40))}.");
        List<List<(Renderer Renderer, int Part, float Height)>> levels = [];
        foreach (var surface in found.OrderBy(surface => surface.Height))
        {
            if (levels.Count == 0 || surface.Height - levels[^1][0].Height > SameLevel)
            {
                levels.Add([]);
            }

            levels[^1].Add(surface);
        }

        int cells = 0;
        foreach (var level in levels.OrderByDescending(level => level.Count).Take(MostLevels))
        {
            cells += Draw(level, ground, water);
            yield return true;
        }

        log.LogInfo($"[Map] Water in {cells} cells, at {levels.Count} heights: {string.Join(", ", levels.Take(MostLevels).Select(level => level[0].Height.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)))}.");
    }

    private static int Draw(List<(Renderer Renderer, int Part, float Height)> level, MapHeights ground, MapHeights water)
    {
        MapCells cells = ground.Cells;
        float wide = cells.Wide * cells.Size, high = cells.High * cells.Size, top = level.Max(surface => surface.Renderer.bounds.max.y) + 10;
        RenderTexture target = new(Pixels, Pixels, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Texture2D copy = new(Pixels, Pixels, TextureFormat.RGBA32, false, true);
        Material paint = new(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
        GameObject holder = new("Outrider water camera") { hideFlags = HideFlags.HideAndDontSave };
        CommandBuffer draw = new() { name = "Outrider water" };
        RenderTexture? active = RenderTexture.active;
        try
        {
            paint.SetInt("_SrcBlend", (int)BlendMode.One);
            paint.SetInt("_DstBlend", (int)BlendMode.Zero);
            paint.SetInt("_Cull", (int)CullMode.Off);
            paint.SetInt("_ZWrite", 0);
            paint.SetInt("_ZTest", (int)CompareFunction.Always);
            paint.color = Color.white;
            foreach ((Renderer renderer, int part, float _) in level)
            {
                draw.DrawRenderer(renderer, paint, part, 0);
            }

            Camera camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = high / 2;
            camera.aspect = wide / high;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1000;
            camera.cullingMask = 0;
            camera.useOcclusionCulling = false;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.renderingPath = RenderingPath.Forward;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0, 0, 0, 0);
            camera.targetTexture = target;
            camera.AddCommandBuffer(CameraEvent.AfterEverything, draw);
            holder.transform.position = new Vector3(cells.MinX + wide / 2, top, cells.MinZ + high / 2);
            holder.transform.rotation = Quaternion.Euler(90, 0, 0);
            camera.Render();
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, Pixels, Pixels), 0, 0, false);
            Span<byte> seen = copy.GetRawTextureData().AsSpan();
            camera.targetTexture = null;

            int count = 0;
            for (int cell = 0; cell < cells.Count; cell++)
            {
                (float x, float z) = cells.Middle(cell);
                int px = Math.Clamp((int)((x - cells.MinX) / wide * Pixels), 0, Pixels - 1), py = Math.Clamp((int)((z - cells.MinZ) / high * Pixels), 0, Pixels - 1), at = (py * Pixels + px) * 4;
                float height = level[0].Height;
                if (seen[at] + seen[at + 1] + seen[at + 2] + seen[at + 3] == 0 || (ground[cell] is { } below && below > height + Shallow) || (water[cell] is { } other && other > height))
                {
                    continue;
                }

                water[cell] = height;
                count++;
            }

            return count;
        }
        finally
        {
            RenderTexture.active = active;
            draw.Dispose();
            UnityEngine.Object.Destroy(holder);
            UnityEngine.Object.Destroy(paint);
            UnityEngine.Object.Destroy(copy);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }
}
