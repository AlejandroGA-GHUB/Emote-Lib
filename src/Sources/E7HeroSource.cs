using System.Collections;
using System.Reflection;
using EmoteWheel.Emotes;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Sources;

/// <summary>
/// Epic Seven heroes running on E7 Core give its co-op wheel a sheet of their own (an <c>E7EmotePage</c>: one emote a row,
/// in their pck at res://&lt;mod id&gt;/e7/&lt;sheet&gt;). Each becomes a page here, read through reflection so EmoteLib
/// needs nothing from E7 Core. Heroes whose sheet a bundled pack already shows (Bellona's, Psyche's) are left to it.
/// </summary>
internal static class E7HeroSource
{
    private const BindingFlags Public = BindingFlags.Public | BindingFlags.Instance;

    public static void Add()
    {
        Type? heroType = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "E7Core")?.GetType("E7Core.E7Hero");
        if (heroType?.GetProperty("All", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is not IEnumerable heroes)
        {
            return;
        }
        HashSet<string> covered = EmoteRegistry.CoveredPaths();
        foreach (object hero in heroes)
        {
            try
            {
                AddHero(hero, covered);
            }
            catch (Exception e)
            {
                Log.Warn($"{ModEntry.LogTag} An Epic Seven hero's emotes couldn't be read ({e.Message}).");
            }
        }
    }

    private static void AddHero(object hero, HashSet<string> covered)
    {
        Type t = hero.GetType();
        if (t.GetProperty("Emotes", Public)?.GetValue(hero) is not { } spec
            || t.GetProperty("ModId", Public)?.GetValue(hero) is not string modId)
        {
            return;
        }
        string name = t.GetProperty("Name", Public)?.GetValue(hero) as string ?? modId;
        Type s = spec.GetType();
        T Get<T>(string key, T fallback) => s.GetProperty(key, Public)?.GetValue(spec) is T v ? v : fallback;
        string path = $"res://{modId}/e7/{Get("Sheet", "emotes.png")}";
        int cell = Get("Cell", 256), frames = Get("Frames", 10), rest = Get("Rest", 5);
        float fps = Get("Fps", 10f);
        if (covered.Contains(path) || cell <= 0 || !Assets.Exists(path))
        {
            return;
        }
        int rows = Math.Clamp(PngHeight(path) / cell, 0, 8);
        if (rows == 0)
        {
            return;
        }
        var pack = new EmotePack("e7-" + modId.ToLowerInvariant(), name, $"{name}'s Epic Seven emotes")
        {
            SourceKey = "EW_SOURCE_E7",
            Order = 12,
            IsFor = t.GetProperty("Character", Public)?.GetValue(hero) is Type character ? Characters.Match(new[] { character.FullName ?? character.Name }) : null,
        };
        pack.Covers.Add(path);
        for (int row = 0; row < rows; row++)
        {
            var visual = new SheetVisual(path, cell, row, 0, frames, fps, rest);
            pack.Emotes.Add(new Emote(pack, $"row{row + 1}", rows == 1 ? name : $"{name} {row + 1}", visual));
        }
        EmoteRegistry.Add(pack);
    }

    /// <summary>A PNG's height from its header (bytes 20-23 of the IHDR chunk), 0 if it isn't one.</summary>
    private static int PngHeight(string path)
    {
        byte[] head = Assets.Head(path, 24);
        return head.Length == 24 && head[1] == 'P' && head[2] == 'N' && head[3] == 'G'
            ? head[20] << 24 | head[21] << 16 | head[22] << 8 | head[23]
            : 0;
    }
}
