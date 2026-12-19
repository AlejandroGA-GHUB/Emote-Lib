using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;

namespace EmoteWheel.Emotes;

/// <summary>A set of emotes from one place (the game, a mod, a pack bundled with EmoteLib), shown as its own page.</summary>
public sealed class EmotePack
{
    public EmotePack(string id, string name, string source)
    {
        Id = id;
        Name = name;
        Source = source;
    }

    /// <summary>Stable id, sent over the network and saved in settings: lower case, no slash.</summary>
    public string Id { get; }

    public string Name { get; }

    /// <summary>Where it came from, for Settings: "Base game", "Bundled with EmoteLib", a mod's name.</summary>
    public string Source { get; }

    /// <summary>A settings_ui line to show instead of <see cref="Source"/>, in the player's language; "{0}" is the pack's name.</summary>
    public string? SourceKey { get; init; }

    public List<Emote> Emotes { get; } = new();

    /// <summary>The characters this pack belongs to: the wheel opens on its page while you play one.</summary>
    public Func<Player, bool>? IsFor { get; set; }

    /// <summary>One of EmoteLib's own packs (its bundled emotewheel.json), for everyone whatever mods they have.</summary>
    public bool Bundled { get; init; }

    /// <summary>Packs found by looking through other mods' files: off until the player turns them on.</summary>
    public bool OffByDefault { get; init; }

    /// <summary>Sorting among packs: lower first. The game is 0, bundled packs 10, mods' own 20, found ones 30.</summary>
    public int Order { get; init; } = 20;

    /// <summary>Resource paths this pack already provides, so the file search doesn't list them a second time.</summary>
    public HashSet<string> Covers { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Emote? Find(string id) => Emotes.FirstOrDefault(e => e.Id == id);

    /// <summary>
    /// Its pages as the mod it comes from lays them out (a name and eight slots each, nulls for empty ones), asked each
    /// time the wheel opens, so a mod's own settings can change them; without it the emotes fill pages eight at a time.
    /// </summary>
    public Func<IReadOnlyList<(string Name, Emote?[] Slots)>>? Pages { get; set; }
}

/// <summary>One emote: what it looks like and what to show a friend who doesn't have it.</summary>
public sealed class Emote
{
    internal Emote(EmotePack pack, string id, string name, EmoteVisual visual)
    {
        Pack = pack;
        Id = id;
        Name = name;
        Visual = visual;
    }

    public EmotePack Pack { get; }

    public string Id { get; }

    public string Name { get; }

    internal EmoteVisual Visual { get; }

    /// <summary>The game's own reaction this is, sent the game's way so everyone sees it; null for custom emotes.</summary>
    public ReactionType? Native { get; init; }

    /// <summary>
    /// For a mod that sends its emotes its own way: shows and sends it as that mod would (in the reaction container, at a
    /// screen position), so friends who have that mod see it, EmoteLib or not. Null: EmoteLib's own way.
    /// </summary>
    internal Action<MegaCrit.Sts2.Core.Nodes.Reaction.NReactionContainer, Godot.Vector2>? SendOwnWay { get; init; }

    /// <summary>Where it sits within a big pack ("Relics", "Powers"), for the lists in Settings; null for none.</summary>
    public string? Group { get; init; }

    /// <summary>What a friend sees if they have EmoteLib but not this emote.</summary>
    public ReactionType Fallback { get; init; } = ReactionType.Exclamation;

    /// <summary>The character this emote belongs to (a character's ping emoticon), if any.</summary>
    public Func<Player, bool>? IsFor { get; init; }

    /// <summary>"pack/emote": how settings and the network name it.</summary>
    public string Key => Pack.Id + "/" + Id;

    public override string ToString() => Key;
}
