using System.Text.Json;
using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace EmoteWheel.Sources;

/// <summary>
/// Packs described by an <c>emotewheel.json</c> at the top of a mod's folder in its pck (res://&lt;mod id&gt;/emotewheel.json).
/// This needs no code and no dependency on EmoteLib: a mod ships the file, and anyone with EmoteLib gets the pack.
/// EmoteLib's own bundled packs come in the same way. See README.md for the format.
/// </summary>
internal static class ManifestSource
{
    public const string FileName = "emotewheel.json";

    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    public static void AddAll()
    {
        foreach (Mod mod in ModManager.GetLoadedMods())
        {
            string? id = mod.manifest?.id;
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }
            string path = $"res://{id}/{FileName}";
            if (!Godot.FileAccess.FileExists(path))
            {
                continue;
            }
            bool ours = id == ModEntry.ModId;
            AddJson(Assets.Text(path), ours ? "Bundled with EmoteLib" : mod.manifest?.name ?? id, id, ours ? 10 : 20, ours);
        }
    }

    /// <summary>Read one emotewheel.json. Paths not starting with res:// or asm: are taken from res://&lt;baseFolder&gt;/.</summary>
    public static int AddJson(string json, string source, string? baseFolder, int order = 20, bool bundled = false)
    {
        int added = 0;
        using JsonDocument doc = JsonDocument.Parse(json, Lenient);
        if (!doc.RootElement.TryGetProperty("packs", out JsonElement packs) || packs.ValueKind != JsonValueKind.Array)
        {
            Log.Warn($"{ModEntry.LogTag} An emotewheel.json from {source} has no \"packs\" list.");
            return 0;
        }
        foreach (JsonElement p in packs.EnumerateArray())
        {
            string? id = Str(p, "id");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }
            var pack = new EmotePack(id, Str(p, "name") ?? id, source)
            {
                Order = p.TryGetProperty("order", out JsonElement o) && o.TryGetInt32(out int n) ? n : order,
                IsFor = Characters.Match(Strs(p, "characters")),
                Bundled = bundled,
                SourceKey = bundled ? "EW_GROUP_BUNDLED" : null,
            };
            foreach (string covered in Strs(p, "covers"))
            {
                pack.Covers.Add(Resolve(covered, baseFolder));
            }
            JsonElement? sheet = p.TryGetProperty("sheet", out JsonElement s) && s.ValueKind == JsonValueKind.Object ? s : null;
            if (p.TryGetProperty("emotes", out JsonElement emotes) && emotes.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement e in emotes.EnumerateArray())
                {
                    if (Read(pack, e, sheet, baseFolder) is { } emote)
                    {
                        pack.Emotes.Add(emote);
                        added++;
                    }
                }
            }
            if (p.TryGetProperty("pages", out JsonElement pages) && pages.ValueKind == JsonValueKind.Array)
            {
                IReadOnlyList<(string, Emote?[])> layout = Pages(pack, pages);
                if (layout.Count > 0)
                {
                    pack.Pages = () => layout;
                }
            }
            EmoteRegistry.Add(pack);
        }
        return added;
    }

    /// <summary>
    /// A pack's own pages: each a name (optional) and up to eight emote ids, clockwise from the right-hand slot, with null
    /// or "" for an empty slot.
    /// </summary>
    private static IReadOnlyList<(string, Emote?[])> Pages(EmotePack pack, JsonElement pages)
    {
        var list = new List<(string, Emote?[])>();
        int count = pages.GetArrayLength();
        foreach (JsonElement page in pages.EnumerateArray())
        {
            if (!page.TryGetProperty("slots", out JsonElement slots) || slots.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            Emote?[] filled = slots.EnumerateArray().Take(EmoteSettings.Slots)
                .Select(slot => slot.ValueKind == JsonValueKind.String ? pack.Find(slot.GetString() ?? "") : null).ToArray();
            if (filled.All(e => e == null))
            {
                continue;
            }
            string name = Str(page, "name") is { Length: > 0 } n ? $"{pack.Name} · {n}" : count == 1 ? pack.Name : $"{pack.Name} {list.Count + 1}/{count}";
            list.Add((name, filled));
        }
        return list;
    }

    private static Emote? Read(EmotePack pack, JsonElement e, JsonElement? packSheet, string? baseFolder)
    {
        string? id = Str(e, "id");
        if (string.IsNullOrWhiteSpace(id) || id.Contains('/'))
        {
            return null;
        }
        EmoteVisual? visual = null;
        if (Str(e, "image") is { } image)
        {
            visual = new TextureVisual(Resolve(image, baseFolder));
        }
        else if (Str(e, "spine") is { } spine)
        {
            visual = new SpineVisual(Resolve(spine, baseFolder), Str(e, "animation"));
        }
        else
        {
            JsonElement? own = e.TryGetProperty("sheet", out JsonElement s) && s.ValueKind == JsonValueKind.Object ? s : null;
            JsonElement? sheet = own ?? packSheet;
            string? path = (own is { } o ? Str(o, "path") : null) ?? (packSheet is { } ps ? Str(ps, "path") : null);
            if (sheet != null && path != null)
            {
                int Int(string key, int fallback) => e.TryGetProperty(key, out JsonElement v) && v.TryGetInt32(out int i) ? i
                    : own is { } a && a.TryGetProperty(key, out v) && v.TryGetInt32(out i) ? i
                    : packSheet is { } b && b.TryGetProperty(key, out v) && v.TryGetInt32(out i) ? i : fallback;
                float fps = e.TryGetProperty("fps", out JsonElement f) && f.TryGetSingle(out float x) ? x
                    : sheet.Value.TryGetProperty("fps", out f) && f.TryGetSingle(out x) ? x : 10f;
                int frames = Int("frames", 1);
                float[]? durations = Millis(e, "durations") ?? (own is { } d ? Millis(d, "durations") : null);
                visual = new SheetVisual(Resolve(path, baseFolder), Int("cell", 256), Int("row", 0), Int("column", 0), frames, fps, Int("rest", frames / 2), durations);
            }
        }
        if (visual == null)
        {
            Log.Warn($"{ModEntry.LogTag} Emote {pack.Id}/{id} skipped: it has no image, sheet or spine.");
            return null;
        }
        if (visual.Path is { } p && !Assets.Exists(p))
        {
            Log.Warn($"{ModEntry.LogTag} Emote {pack.Id}/{id} skipped: {p} isn't there.");
            return null;
        }
        return new Emote(pack, id, Str(e, "name") ?? id, visual)
        {
            Fallback = Reactions.FromName(Str(e, "fallback")) ?? MegaCrit.Sts2.Core.Entities.Multiplayer.ReactionType.Exclamation,
            IsFor = Characters.Match(Strs(e, "characters")),
            Group = Str(e, "group"),
        };
    }

    private static string Resolve(string path, string? baseFolder) =>
        path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith(Assets.AssemblyPrefix, StringComparison.Ordinal) || baseFolder == null
            ? path
            : $"res://{baseFolder}/{path.TrimStart('/')}";

    /// <summary>A list of times in milliseconds, as seconds.</summary>
    private static float[]? Millis(JsonElement e, string key)
    {
        if (!e.TryGetProperty(key, out JsonElement v) || v.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        var list = new List<float>();
        foreach (JsonElement n in v.EnumerateArray())
        {
            if (!n.TryGetSingle(out float ms))
            {
                return null;
            }
            list.Add(ms / 1000f);
        }
        return list.ToArray();
    }

    private static string? Str(JsonElement e, string key) => e.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static IEnumerable<string> Strs(JsonElement e, string key)
    {
        if (!e.TryGetProperty(key, out JsonElement v))
        {
            yield break;
        }
        if (v.ValueKind == JsonValueKind.String)
        {
            yield return v.GetString()!;
        }
        else if (v.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement s in v.EnumerateArray())
            {
                if (s.ValueKind == JsonValueKind.String)
                {
                    yield return s.GetString()!;
                }
            }
        }
    }
}
