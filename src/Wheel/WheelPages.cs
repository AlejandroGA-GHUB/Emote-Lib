using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using EmoteWheel.Sources;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;

namespace EmoteWheel.Wheel;

/// <summary>One page of the wheel: eight slots, clockwise from the right, null where empty.</summary>
internal sealed record WheelPage(string Name, string Key, Emote?[] Slots, EmotePack? Pack);

/// <summary>Which pages the wheel has, in order: your own wheels, then a page per pack that's on (the game's first).</summary>
internal static class WheelPages
{
    /// <summary>Where a pack with fewer than eight emotes puts them: from the top, clockwise.</summary>
    private static readonly int[] TopFirst = { 6, 7, 0, 1, 2, 3, 4, 5 };

    public static List<WheelPage> Build(ReactionType?[] vanillaLayout)
    {
        var pages = new List<WheelPage>();
        List<string[]> wheels = EmoteSettings.Wheels;
        for (int i = 0; i < wheels.Count; i++)
        {
            Emote?[] slots = wheels[i].Select(EmoteRegistry.Find).ToArray();
            if (slots.Any(s => s != null))
            {
                pages.Add(new WheelPage(wheels.Count == 1 ? Text.Get("EW_MY_WHEEL") : Text.Get("EW_MY_WHEEL_N", i + 1), "custom:" + i, slots, null));
            }
        }
        if (EmoteSettings.PackPages || pages.Count == 0)
        {
            foreach (EmotePack pack in EmoteRegistry.Packs.Where(EmoteSettings.OnWheel))
            {
                pages.AddRange(PackPages(pack, vanillaLayout));
            }
        }
        if (pages.Count == 0 && EmoteRegistry.Pack(GameSource.PackId) is { } game)
        {
            pages.AddRange(PackPages(game, vanillaLayout));   // everything turned off: the game's wheel
        }
        return pages;
    }

    public static IEnumerable<WheelPage> PackPages(EmotePack pack, ReactionType?[] vanillaLayout)
    {
        if (pack.Id == GameSource.PackId)
        {
            // the game's page looks exactly like the game's wheel
            Emote?[] slots = vanillaLayout.Select(t => pack.Emotes.FirstOrDefault(e => e.Native == t)).ToArray();
            if (slots.All(s => s == null))
            {
                slots = pack.Emotes.Take(EmoteSettings.Slots).Concat(Enumerable.Repeat<Emote?>(null, EmoteSettings.Slots)).Take(EmoteSettings.Slots).ToArray();
            }
            yield return new WheelPage(pack.Name, "pack:" + pack.Id + ":0", slots, pack);
            yield break;
        }
        if (pack.Pages?.Invoke() is { Count: > 0 } laid)
        {
            for (int c = 0; c < laid.Count; c++)
            {
                Emote?[] slots = laid[c].Slots.Concat(Enumerable.Repeat<Emote?>(null, EmoteSettings.Slots)).Take(EmoteSettings.Slots).ToArray();
                yield return new WheelPage(laid[c].Name, $"pack:{pack.Id}:{c}", slots, pack);
            }
            yield break;
        }
        int count = (pack.Emotes.Count + EmoteSettings.Slots - 1) / EmoteSettings.Slots;
        for (int c = 0; c < count; c++)
        {
            List<Emote> chunk = pack.Emotes.Skip(c * EmoteSettings.Slots).Take(EmoteSettings.Slots).ToList();
            var slots = new Emote?[EmoteSettings.Slots];
            for (int i = 0; i < chunk.Count; i++)
            {
                slots[chunk.Count == EmoteSettings.Slots ? i : TopFirst[i]] = chunk[i];
            }
            yield return new WheelPage(count == 1 ? pack.Name : $"{pack.Name} {c + 1}/{count}", $"pack:{pack.Id}:{c}", slots, pack);
        }
    }

    /// <summary>
    /// The page to open on: the one last used with your character; the first time with a character, its own page if it
    /// has one; else the page last used at all.
    /// </summary>
    public static int Start(List<WheelPage> pages, Player? me)
    {
        string? who = Characters.Key(me);
        int last = pages.FindIndex(p => p.Key == EmoteSettings.LastPage(who));
        if (EmoteSettings.HasLastPage(who) && last >= 0)
        {
            return last;
        }
        if (EmoteRegistry.PackFor(me) is { } mine)
        {
            int i = pages.FindIndex(p => p.Pack == mine);
            if (i >= 0)
            {
                // a character's own emote inside a shared pack (CZN): the page that holds it
                int own = pages.FindIndex(p => p.Pack == mine && p.Slots.Any(e => e?.IsFor != null && Holds(e, me!)));
                return own >= 0 ? own : i;
            }
        }
        return Math.Max(0, last);
    }

    private static bool Holds(Emote e, Player me)
    {
        try
        {
            return e.IsFor!(me);
        }
        catch
        {
            return false;
        }
    }
}
