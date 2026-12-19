using EmoteWheel.Settings;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Wheel;

/// <summary>
/// The game's reaction layer, where every emote shows: the game's reactions, EmoteLib's, and those other mods send their
/// own way. Whatever appears there is sized to the player's choice (about its middle), and past the most allowed on
/// screen the oldest shrinks away early. Nothing here knows any mod: it goes by what enters the layer.
/// </summary>
internal static class ReactionLayer
{
    private static readonly StringName Seen = "emote_wheel_seen";

    /// <summary>What's on the layer, oldest first; the ones already shrinking away are in <see cref="Leaving"/>.</summary>
    private static readonly List<CanvasItem> Live = new();
    private static readonly HashSet<CanvasItem> Leaving = new();

    private static ulong _watched;
    private static bool _warned;

    /// <summary>Start watching the layer (once per layer; safe to call again).</summary>
    public static void Watch(NReactionContainer? container)
    {
        if (container == null || !GodotObject.IsInstanceValid(container) || _watched == container.GetInstanceId())
        {
            return;
        }
        _watched = container.GetInstanceId();
        Live.Clear();
        Leaving.Clear();
        container.ChildEnteredTree += Entered;
    }

    private static void Entered(Node node)
    {
        try
        {
            if (node is not CanvasItem item || item.HasMeta(Seen))
            {
                return;
            }
            item.SetMeta(Seen, true);
            float k = EmoteSettings.EmoteSize / 100f;
            if (item is Control c)
            {
                // the game places a reaction by its top-left corner, from its size: turning about its middle keeps it there
                c.PivotOffset = c.Size * 0.5f;
                c.Resized += () => c.PivotOffset = c.Size * 0.5f;
                c.Scale *= k;
            }
            else if (item is Node2D n)
            {
                n.Scale *= k;   // EmoteLib's own, drawn about their middle
            }
            Live.Add(item);
            item.TreeExiting += () =>
            {
                Live.Remove(item);
                Leaving.Remove(item);
            };
            Trim();
        }
        catch (Exception e)
        {
            if (!_warned)
            {
                _warned = true;
                Log.Warn($"{ModEntry.LogTag} An emote on screen kept the game's size ({e.Message}).");
            }
        }
    }

    /// <summary>Past the most allowed, the oldest shrink away, so the newest always shows.</summary>
    private static void Trim()
    {
        int most = EmoteSettings.MostOnScreen;
        if (most <= 0)
        {
            return;
        }
        List<CanvasItem> staying = Live.Where(i => GodotObject.IsInstanceValid(i) && !Leaving.Contains(i)).ToList();
        for (int i = 0; i < staying.Count - most; i++)
        {
            Leave(staying[i]);
        }
    }

    private static void Leave(CanvasItem item)
    {
        Leaving.Add(item);
        Vector2 from = item is Control c ? c.Scale : item is Node2D n ? n.Scale : Vector2.One;
        Tween tween = item.CreateTween();
        tween.TweenProperty(item, "scale", from * 0.05f, 0.15).SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Back);
        tween.TweenCallback(Callable.From(item.QueueFree));
    }

    /// <summary>Every run (singleplayer too) sets the layer's networking up before anything shows on it.</summary>
    [HarmonyPatch(typeof(NReactionContainer), nameof(NReactionContainer.InitializeNetworking))]
    private static class WatchPatch
    {
        private static void Postfix(NReactionContainer __instance) => Watch(__instance);
    }
}
