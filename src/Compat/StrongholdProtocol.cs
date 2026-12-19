using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using EmoteWheel.Emotes;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Compat;

/// <summary>
/// The Stronghold Protocol emoji mod (Arknights: 42 emotes of PRTS, Amiya, the Doctor, Originium Slugs and Wiš'adel). It
/// swaps the reaction wheel for its own seven pages and sends each emote as a reaction id of its own, which its patches
/// carry over the network and turn back into its picture. Here its emotes are one pack laid out on its seven pages, sent
/// the same way (so friends with only that mod see them too); its wheel is taken over (<see cref="WheelTakeover"/>) and
/// what it left on the wheel (its page line, dimmed slices, its pictures in the game's slots) is put back.
/// </summary>
internal static class StrongholdProtocol
{
    public const string HarmonyId = "DeriitoMe.StrongholdProtocolEmoji";

    private const string Atlas = "StrongholdProtocolEmoji.EmoteAtlas", Folder = "res://StrongholdProtocolEmoji/emotes/", PageLine = "ArknightsPageIndicator";

    /// <summary>Names its files start with, besides the number: the series, already said by the page.</summary>
    private static readonly string[] Prefixes = { "amiya_", "doctor_", "slug_", "wisadel_" };

    private static bool? _here;

    private static bool Here => _here ??= AccessTools.TypeByName(Atlas) != null;

    public static void Add()
    {
        Type? atlas = AccessTools.TypeByName(Atlas);
        if (atlas == null)
        {
            return;
        }
        if (AccessTools.Field(atlas, "AllEmotes")?.GetValue(null) is not IEnumerable all
            || AccessTools.Method(atlas, "GetTexture", new[] { typeof(int) }) is not { } getTexture)
        {
            Log.Warn($"{ModEntry.LogTag} Stronghold Protocol emoji is here, but its emote table has moved: its emotes are left off the wheel.");
            return;
        }
        var picture = AccessTools.MethodDelegate<Func<int, Texture2D?>>(getTexture);

        // its pages: a series name and eight reaction ids each (0 for an empty slot)
        var laid = new List<(string Series, int[] Slots)>();
        var series = new Dictionary<int, string>();
        if (AccessTools.Field(atlas, "Pages")?.GetValue(null) is IEnumerable pages)
        {
            foreach (object page in pages)
            {
                string name = Series(Read<string>(page, "SeriesLabel") ?? "");
                int[] slots = Read<int[]>(page, "Slots") ?? Array.Empty<int>();
                laid.Add((name, slots));
                foreach (int id in slots.Where(id => id > 0))
                {
                    series.TryAdd(id, name);
                }
            }
        }

        var pack = new EmotePack("stronghold_protocol", "Arknights: Stronghold Protocol", "From the Stronghold Protocol emoji mod") { SourceKey = "EW_SOURCE_STRONGHOLD" };
        pack.Covers.Add(Folder);
        var byId = new Dictionary<int, Emote>();
        foreach (object def in all)
        {
            int id = Read<int>(def, "ReactionId");
            string? path = Read<string>(def, "PckPath");
            if (id <= 0 || string.IsNullOrEmpty(path))
            {
                continue;
            }
            string stem = System.IO.Path.GetFileNameWithoutExtension(path);   // "13_amiya_smile"
            string emoteId = Regex.Replace(stem.ToLowerInvariant(), "[^a-z0-9_]+", "_");
            if (pack.Find(emoteId) != null)
            {
                continue;
            }
            var emote = new Emote(pack, emoteId, Name(stem, series.GetValueOrDefault(id)), new TextureVisual(path)) {
                SendOwnWay = (container, at) =>
                {
                    if (picture(id) is { } tex)
                    {
                        container.DoLocalReaction(tex, at);
                    }
                },
            };
            pack.Emotes.Add(emote);
            byId[id] = emote;
        }
        if (pack.Emotes.Count == 0)
        {
            return;
        }
        if (laid.Count > 0)
        {
            IReadOnlyList<(string, Emote?[])> layout = laid.Select((p, i) => (PageName(laid, i), p.Slots.Select(id => byId.GetValueOrDefault(id)).ToArray())).ToList();
            pack.Pages = () => layout;
        }
        EmoteRegistry.Add(pack);
    }

    /// <summary>
    /// After its wheel patches are gone: its page line off the wheel, every slice back to full colour, and the game's own
    /// reactions back in the slots it filled with its pictures.
    /// </summary>
    public static void Tidy(NReactionWheel wheel)
    {
        if (!Here)
        {
            return;
        }
        if (wheel.GetNodeOrNull(PageLine) is { } line)
        {
            line.QueueFree();
        }
        string[] wedges = Wheel.WheelPatches.Wedges;
        for (int i = 0; i < wedges.Length; i++)
        {
            if (wheel.GetNodeOrNull<NReactionWheelWedge>(wedges[i]) is not { } wedge)
            {
                continue;
            }
            wedge.Modulate = Colors.White;
            if (wedge.GetNodeOrNull<TextureRect>("TextureRect") is { } icon && Reactions.FromPath(icon.Texture?.ResourcePath) == null && i < Reactions.All.Length)
            {
                icon.Texture = ResourceLoader.Load<Texture2D>(Reactions.All[i].Path);
                icon.Visible = true;
            }
        }
    }

    /// <summary>"ORIGINIUM SLUG" to "Originium Slug"; "PRTS" stays as it is.</summary>
    private static string Series(string label) =>
        label.Length <= 4 && label.All(char.IsUpper) ? label : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(label.ToLowerInvariant());

    /// <summary>A page's name, numbered when its series spans more than one: "Arknights · Originium Slug 1/2".</summary>
    private static string PageName(List<(string Series, int[] Slots)> laid, int index)
    {
        string name = laid[index].Series;
        int count = laid.Count(p => p.Series == name);
        string shown = string.IsNullOrEmpty(name) ? "Arknights" : $"Arknights · {name}";
        if (count < 2)
        {
            return shown;
        }
        int nth = laid.Take(index + 1).Count(p => p.Series == name);
        return $"{shown} {nth}/{count}";
    }

    /// <summary>"13_amiya_smile" in the series "Amiya" to "Amiya · Smile".</summary>
    private static string Name(string stem, string? series)
    {
        string rest = Regex.Replace(stem, @"^\d+_", "");
        foreach (string prefix in Prefixes)
        {
            if (rest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                rest = rest[prefix.Length..];
                break;
            }
        }
        string words = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(rest.Replace('_', ' ').ToLowerInvariant());
        return string.IsNullOrEmpty(series) ? words : $"{series} · {words}";
    }

    private static T? Read<T>(object from, string member)
    {
        object? value = AccessTools.Property(from.GetType(), member)?.GetValue(from) ?? AccessTools.Field(from.GetType(), member)?.GetValue(from);
        return value is T t ? t : default;
    }
}
