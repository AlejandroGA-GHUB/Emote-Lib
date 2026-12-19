using System.Reflection;
using System.Text.RegularExpressions;
using EmoteWheel.Emotes;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace EmoteWheel.Sources;

/// <summary>
/// The catch-all for mods that ship emotes without telling anyone: every loaded mod's folder in the packs
/// (res://&lt;mod id&gt;/) and the pictures embedded in its dlls are searched for files named like emotes (emote, emoticon,
/// emoji, reaction, sticker, ping). Whatever no other pack already shows becomes a "found" pack for that mod, off until
/// the player turns it on in Settings, since a name alone can't tell a real emote from a sprite sheet or a UI icon.
/// The mods whose emotes EmoteLib bundles are left out (<see cref="Bundled"/>).
/// </summary>
internal static class DiscoverySource
{
    private static readonly Regex Named = new(@"(emote|emoti|emoji|reaction|sticker|(^|[_\-\s.])ping([_\-\s.]|$))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] Pictures = { ".png", ".webp", ".jpg", ".jpeg" };

    private const int MaxDepth = 8, MaxEntries = 20000, MaxPerMod = 48;

    /// <summary>
    /// Mods whose emotes EmoteLib already bundles, never searched: the Chaos Zero Nightmare mods (CznCore and every mod
    /// built on it), Bellona and Psyche. Anything they carry is in the Epic Seven and CZN packs already.
    /// </summary>
    private static readonly HashSet<string> Bundled = new(StringComparer.OrdinalIgnoreCase) { "CznCore", "LoneCrescentBellona", "PsycheMod" };

    private static bool Exempt(ModManifest? manifest) =>
        manifest?.id is { } id && (Bundled.Contains(id) || manifest.dependencies?.Any(d => d?.id is { } dep && dep.Equals("CznCore", StringComparison.OrdinalIgnoreCase)) == true);

    public static void Add()
    {
        HashSet<string> covered = EmoteRegistry.CoveredPaths();
        var coveredStems = new HashSet<string>(covered.Select(Stem), StringComparer.OrdinalIgnoreCase);
        // a covered path ending in "/" is a whole folder some pack takes the place of
        string[] coveredFolders = covered.Where(c => c.EndsWith('/')).ToArray();
        foreach (Mod mod in ModManager.GetLoadedMods())
        {
            string? id = mod.manifest?.id;
            if (string.IsNullOrEmpty(id) || id == ModEntry.ModId || Exempt(mod.manifest))
            {
                continue;
            }
            var hits = new List<(string Path, bool Spine)>();
            int budget = MaxEntries;
            Walk($"res://{id}", 0, false, hits, ref budget);
            foreach (Assembly asm in mod.assemblies)
            {
                Embedded(asm, hits);
            }
            hits.RemoveAll(h => covered.Contains(h.Path) || coveredStems.Contains(Stem(h.Path))
                || coveredFolders.Any(f => h.Path.StartsWith(f, StringComparison.OrdinalIgnoreCase)));
            if (hits.Count == 0)
            {
                continue;
            }
            string name = mod.manifest?.name ?? id;
            var pack = new EmotePack("found-" + id.ToLowerInvariant(), name, $"Found in {name}'s files") { OffByDefault = true, Order = 30, SourceKey = "EW_SOURCE_FOUND" };
            foreach (var (path, spine) in hits.Take(MaxPerMod))
            {
                string emoteId = Regex.Replace(Stem(path)[(Stem(path).LastIndexOf('/') + 1)..].ToLowerInvariant(), "[^a-z0-9_]+", "_");
                if (pack.Find(emoteId) != null)
                {
                    continue;
                }
                EmoteVisual visual = spine ? new SpineVisual(path, null) : new TextureVisual(path);
                pack.Emotes.Add(new Emote(pack, emoteId, Pretty(emoteId), visual));
            }
            EmoteRegistry.Add(pack);
        }
    }

    /// <summary>Files named like emotes, and every picture in a folder named like one ("emotes/", "emoji/").</summary>
    private static void Walk(string dir, int depth, bool named, List<(string, bool)> hits, ref int budget)
    {
        if (depth > MaxDepth || budget <= 0 || !DirAccess.DirExistsAbsolute(dir))
        {
            return;
        }
        // an exported pack lists an imported picture as "x.png.import" (and maybe "x.png.remap"), a plain one as "x.png"
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in DirAccess.GetFilesAt(dir))
        {
            budget--;
            names.Add(file.EndsWith(".import", StringComparison.OrdinalIgnoreCase) ? file[..^7] : file.EndsWith(".remap", StringComparison.OrdinalIgnoreCase) ? file[..^6] : file);
        }
        foreach (string file in names)
        {
            if (!named && !Named.IsMatch(file))
            {
                continue;
            }
            string path = $"{dir}/{file}";
            string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
            if (file.EndsWith("_data.tres", StringComparison.OrdinalIgnoreCase))
            {
                hits.Add((path, true));
            }
            else if (Pictures.Contains(ext) && !names.Contains(System.IO.Path.GetFileNameWithoutExtension(file) + ".atlas"))   // not a Spine atlas page
            {
                hits.Add((path, false));
            }
        }
        foreach (string sub in DirAccess.GetDirectoriesAt(dir))
        {
            if (!sub.StartsWith('.'))
            {
                Walk($"{dir}/{sub}", depth + 1, named || Named.IsMatch(sub), hits, ref budget);
            }
        }
    }

    private static void Embedded(Assembly asm, List<(string, bool)> hits)
    {
        string[] names;
        try
        {
            names = asm.GetManifestResourceNames();
        }
        catch
        {
            return;
        }
        string asmName = asm.GetName().Name ?? "";
        foreach (string res in names)
        {
            if (Named.IsMatch(res) && Pictures.Contains(System.IO.Path.GetExtension(res).ToLowerInvariant()))
            {
                hits.Add(($"{Assets.AssemblyPrefix}{asmName}:{res}", false));
            }
        }
    }

    /// <summary>A file's folder and name without extension or a Spine "_data" ending: the files of one emote share it.</summary>
    private static string Stem(string path)
    {
        string p = path;
        int dot = p.LastIndexOf('.');
        if (dot > p.LastIndexOf('/'))
        {
            p = p[..dot];
        }
        return p.EndsWith("_data", StringComparison.OrdinalIgnoreCase) ? p[..^5] : p;
    }

    private static string Pretty(string id)
    {
        string s = id.Replace('_', ' ').Trim();
        return s.Length == 0 ? id : char.ToUpperInvariant(s[0]) + s[1..];
    }
}
