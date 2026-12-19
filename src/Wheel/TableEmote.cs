using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Wheel;

/// <summary>A custom emote over the table: it drifts up as the game's reactions do, playing, then fades.</summary>
internal static class TableEmote
{
    private const float Shown = 132f;

    public static void Show(NReactionContainer container, Emote emote, Vector2 at)
    {
        EmoteView view = emote.Visual.Create(Shown);
        view.Playing = true;
        Node2D node = view.Root;
        node.Modulate = new Color(1f, 1f, 1f, 0f);
        container.AddChild(node);
        node.GlobalPosition = at;
        float life = emote.Visual.Duration;
        Vector2 to = node.Position + Vector2.Up.Rotated(Mathf.DegToRad((float)GD.RandRange(-30.0, 30.0))) * (float)GD.RandRange(40.0, 60.0);
        Tween tween = node.CreateTween().SetParallel();
        tween.TweenProperty(node, "position", to, 0.3).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tween.TweenProperty(node, "modulate:a", 1f, 0.3).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        tween.TweenProperty(node, "modulate:a", 0f, 0.2).SetDelay(life - 0.2f);
        tween.Chain().TweenCallback(Callable.From(node.QueueFree));
    }

    /// <summary>Start decoding every shown pack's pictures, so a friend's first emote doesn't arrive blank.</summary>
    public static void Warm()
    {
        foreach (EmotePack pack in EmoteRegistry.Packs.Where(p => EmoteSettings.OnWheel(p) || (EmoteSettings.Shown(p) && !p.OffByDefault)))
        {
            foreach (Emote e in pack.Emotes.Where(e => e.SendOwnWay == null))   // the others arrive their own mod's way
            {
                e.Visual.Warm();
            }
        }
    }
}
