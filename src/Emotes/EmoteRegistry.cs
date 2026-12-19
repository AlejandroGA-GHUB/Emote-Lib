using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Emotes;

/// <summary>
/// Every emote EmoteLib knows, by pack. Filled the first time anything asks (all mods have loaded by then) from each
/// source in turn: the game's own, every mod's emotewheel.json (EmoteLib's bundled packs included), adapters for mods
/// that register emotes their own way (CZN's ping emoticons), mods calling <see cref="EmoteWheelApi"/>, and last a search
/// of mods' files for anything that looks like an emote.
/// </summary>
public static class EmoteRegistry
{
    private static readonly List<EmotePack> PackList = new();
    private static readonly List<Action> Queued = new();
    private static bool _filled, _filling;

    public static IReadOnlyList<EmotePack> Packs
    {
        get
        {
            Fill();
            return PackList;
        }
    }

    public static EmotePack? Pack(string id)
    {
        Fill();
        return PackList.FirstOrDefault(p => p.Id == id);
    }

    public static Emote? Find(string packId, string emoteId) => Pack(packId)?.Find(emoteId);

    /// <summary>"pack/emote".</summary>
    public static Emote? Find(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        int slash = key.IndexOf('/');
        return slash <= 0 ? null : Find(key[..slash], key[(slash + 1)..]);
    }

    /// <summary>The pack for <paramref name="player"/>'s character, if one is: a pack made for it, or one holding its emote.</summary>
    public static EmotePack? PackFor(Player? player)
    {
        if (player == null)
        {
            return null;
        }
        foreach (EmotePack pack in Packs)
        {
            if (Safe(pack.IsFor, player) || pack.Emotes.Any(e => Safe(e.IsFor, player)))
            {
                return pack;
            }
        }
        return null;
    }

    private static bool Safe(Func<Player, bool>? test, Player player)
    {
        try
        {
            return test != null && test(player);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Add a pack, or add to the one with the same id (a mod adding to a pack another one started). Emotes whose id is
    /// already in it are skipped. Before the registry fills, the pack waits until then.
    /// </summary>
    public static void Add(EmotePack pack)
    {
        if (!_filled && !_filling)
        {
            Queued.Add(() => Add(pack));
            return;
        }
        AddNow(pack);
    }

    /// <summary>Run <paramref name="action"/> while the registry fills, or now if it already has.</summary>
    internal static void WhenFilling(Action action)
    {
        if (_filled || _filling)
        {
            action();
        }
        else
        {
            Queued.Add(action);
        }
    }

    private static void AddNow(EmotePack pack)
    {
        if (string.IsNullOrWhiteSpace(pack.Id) || pack.Id.Contains('/'))
        {
            Log.Warn($"{ModEntry.LogTag} Pack \"{pack.Id}\" skipped: its id can't be empty or hold a slash.");
            return;
        }
        EmotePack? same = PackList.FirstOrDefault(p => p.Id == pack.Id);
        if (same == null)
        {
            PackList.Add(pack);
            PackList.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return;
        }
        foreach (Emote e in pack.Emotes)
        {
            if (same.Find(e.Id) == null)
            {
                same.Emotes.Add(new Emote(same, e.Id, e.Name, e.Visual) { Native = e.Native, Fallback = e.Fallback, IsFor = e.IsFor, SendOwnWay = e.SendOwnWay, Group = e.Group });
            }
        }
        same.Covers.UnionWith(pack.Covers);
        same.IsFor ??= pack.IsFor;
    }

    internal static void Fill()
    {
        if (_filled || _filling)
        {
            return;
        }
        _filling = true;
        Run("the game", Sources.GameSource.Add);
        Run("emotewheel.json files", Sources.ManifestSource.AddAll);
        Run("CZN ping emoticons", Sources.CznPingSource.Add);
        Run("Epic Seven heroes", Sources.E7HeroSource.Add);
        Run("Stronghold Protocol emoji", Compat.StrongholdProtocol.Add);
        Run("Emote+", Compat.EmotePlus.Add);
        foreach (Action queued in Queued)
        {
            Run("a mod's API call", queued);
        }
        Queued.Clear();
        Run("the file search", Sources.DiscoverySource.Add);
        _filling = false;
        _filled = true;
        foreach (EmotePack pack in PackList.Where(p => p.Emotes.Count == 0).ToList())
        {
            PackList.Remove(pack);
        }
        Log.Info($"{ModEntry.LogTag} {PackList.Count} packs, {PackList.Sum(p => p.Emotes.Count)} emotes: {string.Join(", ", PackList.Select(p => $"{p.Id} ({p.Emotes.Count})"))}.");
    }

    private static void Run(string what, Action source)
    {
        try
        {
            source();
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} Couldn't read emotes from {what}: {e.Message}");
        }
    }

    /// <summary>Every path some pack already shows, so the file search skips them.</summary>
    internal static HashSet<string> CoveredPaths()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (EmotePack pack in PackList)
        {
            paths.UnionWith(pack.Covers);
            foreach (Emote e in pack.Emotes)
            {
                if (e.Visual.Path is { } p)
                {
                    paths.Add(p);
                }
            }
        }
        return paths;
    }
}
