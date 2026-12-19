using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Wheel;

/// <summary>Sending custom emotes to friends and showing theirs.</summary>
internal static class EmoteNet
{
    private static readonly AccessTools.FieldRef<NReactionContainer, ReactionSynchronizer?> Sync = AccessTools.FieldRefAccess<NReactionContainer, ReactionSynchronizer?>("_synchronizer");

    /// <summary>Show <paramref name="emote"/> where the wheel was opened, and send it to everyone else.</summary>
    public static void Send(Emote emote, Vector2 at)
    {
        if (NGame.Instance?.ReactionContainer is not { } container)
        {
            return;
        }
        ReactionLayer.Watch(container);
        if (emote.Native is { } native)
        {
            container.DoLocalReaction(PreloadedTexture(native), at);   // the game's own way: everyone sees it
            return;
        }
        if (emote.SendOwnWay is { } own)
        {
            own(container, at);   // the way its own mod sends it
            return;
        }
        TableEmote.Show(container, emote, at);
        Sync(container)?.NetService.SendMessage(new ZzEmoteWheelMessage
        {
            pack = emote.Pack.Id,
            emote = emote.Id,
            fallback = emote.Fallback,
            at = NetCursorHelper.GetNormalizedPosition(at, container),
        });
    }

    private static Texture2D PreloadedTexture(ReactionType type) =>
        ResourceLoader.Load<Texture2D>(Reactions.All.First(r => r.Type == type).Path);

    private static void Received(ZzEmoteWheelMessage message, ulong sender)
    {
        if (!message.valid || NGame.Instance?.ReactionContainer is not { } container)
        {
            return;
        }
        ReactionLayer.Watch(container);
        Vector2 at = NetCursorHelper.GetControlSpacePosition(message.at, container);
        EmotePack? pack = EmoteRegistry.Pack(message.pack);
        if (pack != null && !EmoteSettings.Shown(pack))
        {
            return;
        }
        if (pack?.Find(message.emote) is { } emote)
        {
            TableEmote.Show(container, emote, at);
        }
        else if (Reactions.IsValid(message.fallback))
        {
            container.DoRemoteReaction(message.fallback, at);   // a pack this player doesn't have
        }
    }

    /// <summary>Listens wherever the game listens for its own reactions.</summary>
    [HarmonyPatch(typeof(ReactionSynchronizer))]
    private static class ListenPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(MethodType.Constructor, typeof(INetGameService), typeof(NReactionContainer))]
        private static void Open(INetGameService netService)
        {
            netService.RegisterMessageHandler<ZzEmoteWheelMessage>(Received);
            if (netService.Type != NetGameType.Singleplayer)
            {
                TableEmote.Warm();
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(ReactionSynchronizer.Dispose))]
        private static void Close(ReactionSynchronizer __instance) => __instance.NetService.UnregisterMessageHandler<ZzEmoteWheelMessage>(Received);
    }
}

/// <summary>
/// A custom emote: its pack and id by name (so players with different packs never mix emotes up), the game reaction to
/// show if the pack is missing, and where the sender's mouse was.
/// <para>Named to sort last: the game numbers message types by name, with mods that don't affect gameplay at the end, so
/// a friend without EmoteLib gets an id past their last message and drops it with a warning instead of misreading it.
/// Starts with a magic number, so stray bytes are never taken for an emote.</para>
/// </summary>
public struct ZzEmoteWheelMessage : INetMessage, IPacketSerializable
{
    private const int Magic = 0x45574C, MagicBits = 24;

    public string pack;
    public string emote;
    public ReactionType fallback;
    public Vector2 at;
    public bool valid;

    public bool ShouldBroadcast => true;
    public NetTransferMode Mode => NetTransferMode.Unreliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteInt(Magic, MagicBits);
        writer.WriteString(pack ?? "");
        writer.WriteString(emote ?? "");
        writer.WriteInt((int)fallback, 8);
        writer.WriteVector2(at, NetCursorHelper.quantizeParams, NetCursorHelper.quantizeParams);
    }

    public void Deserialize(PacketReader reader)
    {
        valid = false;
        pack = emote = "";
        try
        {
            if (reader.ReadInt(MagicBits) != Magic)
            {
                return;
            }
            pack = reader.ReadString();
            emote = reader.ReadString();
            fallback = (ReactionType)reader.ReadInt(8);
            at = reader.ReadVector2(NetCursorHelper.quantizeParams, NetCursorHelper.quantizeParams);
            valid = true;
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} An emote message couldn't be read ({e.Message}).");
        }
    }
}
