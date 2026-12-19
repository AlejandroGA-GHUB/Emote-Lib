using EmoteWheel.Emotes;

namespace EmoteWheel.Sources;

/// <summary>The game's eight reactions, as a pack: sent the game's way, so friends without EmoteLib see them too.</summary>
internal static class GameSource
{
    public const string PackId = "game";

    public static void Add()
    {
        var pack = new EmotePack(PackId, "Slay the Spire 2", "Base game") { Order = 0, SourceKey = "EW_SOURCE_GAME" };
        foreach (var r in Reactions.All)
        {
            pack.Emotes.Add(new Emote(pack, r.Id, r.Name, new TextureVisual(r.Path)) { Native = r.Type, Fallback = r.Type });
        }
        EmoteRegistry.Add(pack);
    }
}
