using EmoteWheel.Emotes;
using EmoteWheel.Sources;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;

namespace EmoteWheel;

/// <summary>
/// For mods that would rather add emotes from code than ship an emotewheel.json. Call it from your mod's initializer, at
/// any point: packs added before EmoteLib has gathered its emotes wait until then. To avoid a hard dependency, call it
/// through reflection, e.g.
/// <code>Type.GetType("EmoteWheel.EmoteWheelApi, EmoteWheel")?.GetMethod("RegisterJson")?.Invoke(null, new object?[] { json, "My Mod", "MyMod" });</code>
/// Friends need the same pack (the same mod) to see a custom emote; without it they see its fallback reaction.
/// </summary>
public static class EmoteWheelApi
{
    public const int Version = 1;

    /// <summary>
    /// Packs in the emotewheel.json format (see README.md). Relative paths are read from res://&lt;baseFolder&gt;/; leave it
    /// null if every path is a full res:// path.
    /// </summary>
    public static void RegisterJson(string json, string source, string? baseFolder)
    {
        EmoteRegistry.WhenFilling(() => ManifestSource.AddJson(json, source, baseFolder));
    }

    /// <summary>One emote drawn from a texture your code provides (asked for every frame until it isn't null).</summary>
    public static void RegisterTexture(string packId, string packName, string source, string emoteId, string emoteName, Func<Texture2D?> texture, string fallback = "exclamation")
    {
        var pack = new EmotePack(packId, packName, source);
        pack.Emotes.Add(new Emote(pack, emoteId, emoteName, new CallbackVisual(texture)) { Fallback = Reactions.FromName(fallback) ?? ReactionType.Exclamation });
        EmoteRegistry.Add(pack);
    }
}
