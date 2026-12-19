using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Compat;

/// <summary>
/// Emote+ (snoe1024): emotes made from the game's own art (ancients, powers, relics, potions, creatures, characters,
/// enchantments, modifiers, a few memes) and from the content mods you have on, around a thousand in all. Its own menu picks
/// which of them its wheel shows, and in what order. Here they're one pack: every emote it has (for your own wheels and
/// Settings, grouped as Emote+ groups them), and on the wheel the pages its menu picks, read each time the wheel opens.
/// Each is sent the Emote+ way (it shows where you point and reaches friends with Emote+, as its own wheel does); its wheel
/// itself is taken over (<see cref="WheelTakeover"/>), while its sending, receiving and menu stay its own.
/// </summary>
internal static class EmotePlus
{
    public const string HarmonyId = "EmotePlus";

    private const string Ns = "EmotePlus.EmotePlusCode.";

    /// <summary>Its categories, in the order they're listed, with what each group is called.</summary>
    private static readonly (string Category, string Group)[] Groups =
    {
        ("Ancient", "Ancients"), ("Character", "Characters"), ("Power", "Powers"), ("Relic", "Relics"), ("Potion", "Potions"),
        ("Enchantment", "Enchantments"), ("Creature", "Creatures"), ("Modifier", "Modifiers"), ("Meme", "Memes"), ("None", "Other"),
    };

    public static void Add()
    {
        Type? images = AccessTools.TypeByName(Ns + "Reaction.EmoteImages"), catalog = AccessTools.TypeByName(Ns + "Reaction.EmoteCatalog"),
            strings = AccessTools.TypeByName(Ns + "Extensions.StringExtensions"), local = AccessTools.TypeByName(Ns + "Reaction.LocalEmote"),
            emoteType = AccessTools.TypeByName(Ns + "Reaction.EmoteType");
        if (images == null && catalog == null)
        {
            return;   // not here
        }
        MethodInfo? slots = AccessTools.PropertyGetter(images, "WheelSlots"), visible = AccessTools.Method(images, "VisibleSlots"),
            get = emoteType == null ? null : AccessTools.Method(catalog, "Get", new[] { emoteType }),
            path = emoteType == null ? null : AccessTools.Method(strings, "GetEmotePath", new[] { emoteType }),
            send = emoteType == null ? null : AccessTools.Method(local, "Do", new[] { typeof(NReactionContainer), emoteType, typeof(Vector2) });
        if (slots == null || visible == null || get == null || path == null || send == null)
        {
            Log.Warn($"{ModEntry.LogTag} Emote+ is here, but it has changed inside: its emotes are left off the wheel.");
            return;
        }

        var pack = new EmotePack("emoteplus", "Emote+", "From Emote+") { SourceKey = "EW_SOURCE_FROM" };
        pack.Covers.Add("res://EmotePlus/");   // its pictures are all here, so the file search leaves them be
        var byType = new Dictionary<int, Emote>();
        var listed = new List<(int Order, int Index, Emote Emote)>();
        int index = 0;
        foreach (object type in (IEnumerable)slots.Invoke(null, null)!)
        {
            int id = Convert.ToInt32(type, CultureInfo.InvariantCulture);
            if (id is >= 1 and <= 8)
            {
                continue;   // the game's own reactions: its pack has them
            }
            object? def = get.Invoke(null, new[] { type });
            string? name = Read<string>(def, "Name"), asset = Read<string>(def, "AssetName");
            string category = Read<object>(def, "Category")?.ToString() ?? "None";
            if (string.IsNullOrEmpty(name) || path.Invoke(null, new[] { type }) is not string picture)
            {
                continue;
            }
            string emoteId = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9_]+", "_");
            if (pack.Find(emoteId) != null)
            {
                continue;
            }
            int group = Array.FindIndex(Groups, g => g.Category == category);
            object boxed = type;
            var emote = new Emote(pack, emoteId, Pretty(asset ?? name), new TextureVisual(picture))
            {
                Group = group >= 0 ? Groups[group].Group : category,
                SendOwnWay = (container, at) => Send(send, container, boxed, at),
            };
            byType[id] = emote;
            listed.Add((group < 0 ? Groups.Length : group, index++, emote));
        }
        if (listed.Count == 0)
        {
            return;
        }
        pack.Emotes.AddRange(listed.OrderBy(e => e.Order).ThenBy(e => e.Index).Select(e => e.Emote));
        pack.Pages = () => Pages(visible, byType);
        EmoteRegistry.Add(pack);
    }

    /// <summary>The emotes its menu picks, in its order, eight to a page; the game's own reactions among them stay the game's.</summary>
    private static IReadOnlyList<(string, Emote?[])> Pages(MethodInfo visible, Dictionary<int, Emote> byType)
    {
        var picked = new List<Emote>();
        try
        {
            foreach (object type in (IEnumerable)visible.Invoke(null, null)!)
            {
                int id = Convert.ToInt32(type, CultureInfo.InvariantCulture);
                Emote? emote = id is >= 1 and <= 8
                    ? EmoteRegistry.Find(Sources.GameSource.PackId, Reactions.All.FirstOrDefault(r => (int)r.Type == id).Id ?? "")
                    : byType.GetValueOrDefault(id);
                if (emote != null)
                {
                    picked.Add(emote);
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} Couldn't read Emote+'s picks ({(e.InnerException ?? e).Message}).");
        }
        int count = (picked.Count + EmoteSettings.Slots - 1) / EmoteSettings.Slots;
        return Enumerable.Range(0, count).Select(c => (count == 1 ? "Emote+" : $"Emote+ {c + 1}/{count}",
            picked.Skip(c * EmoteSettings.Slots).Take(EmoteSettings.Slots).Cast<Emote?>().ToArray())).ToList();
    }

    private static void Send(MethodInfo send, NReactionContainer container, object type, Vector2 at)
    {
        try
        {
            send.Invoke(null, new[] { container, type, (object)at });
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} Emote+ couldn't send an emote ({(e.InnerException ?? e).Message}).");
        }
    }

    /// <summary>"hello_world" to "Hello World".</summary>
    private static string Pretty(string asset) =>
        CultureInfo.InvariantCulture.TextInfo.ToTitleCase(asset.Replace('_', ' ').Trim().ToLowerInvariant());

    private static T? Read<T>(object? from, string member)
    {
        if (from == null)
        {
            return default;
        }
        object? value = AccessTools.Property(from.GetType(), member)?.GetValue(from) ?? AccessTools.Field(from.GetType(), member)?.GetValue(from);
        return value is T t ? t : default;
    }
}
