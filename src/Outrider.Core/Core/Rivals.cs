namespace Outrider.Core;

/// <summary>Other mods that do the same work. Two of them on one bot would fight each other, so ours steps back.</summary>
public static class Rivals
{
    private static readonly (string Word, ModuleId Module)[] Known =
    [
        ("sain", ModuleId.Overwatch),
        ("lootingbots", ModuleId.Magpie),
        ("questingbots", ModuleId.Errand),
        ("orbit", ModuleId.Errand),
        ("phobos", ModuleId.Errand),
        ("botplacementsystem", ModuleId.Muster),
        ("moar", ModuleId.Muster),
        ("donuts", ModuleId.Muster),
        ("betterspawns", ModuleId.Muster),
    ];

    /// <param name="mod">Name or identifier of a loaded mod.</param>
    /// <returns>The module that steps back, or null.</returns>
    public static ModuleId? ModuleFor(string mod)
    {
        string[] words = mod.ToLowerInvariant().Split('.', ' ', '-', '_');
        string joined = string.Concat(words);
        foreach ((string word, ModuleId module) in Known)
        {
            // Short names must be a whole word, or they turn up inside others.
            if (word.Length > 6 ? joined.Contains(word) : words.Contains(word))
            {
                return module;
            }
        }

        return null;
    }
}
