using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Wheel;

/// <summary>
/// Emote binds: a key or mouse button (with Shift, Ctrl or Alt if wanted) that sends one emote straight away, at the
/// mouse, wherever the wheel could open. Made in Settings, under the wheel builder. They're read from the wheel's own
/// input (<see cref="WheelPatches"/>), which sees every press whether the wheel is open or not; the wheel's key always
/// opens the wheel instead.
/// </summary>
internal static class EmoteBinds
{
    public const int Most = 12;

    /// <summary>The least time between two sends, so a key mashed doesn't flood friends.</summary>
    private const ulong Gap = 200;

    private static ulong _last;

    /// <summary>While Settings waits for a bind's key, binds send nothing.</summary>
    public static bool Listening { get; set; }

    /// <summary>
    /// A key press or mouse button as a bind's key: the wheel key's form ("key:&lt;code&gt;", "mouse:&lt;button&gt;") and the
    /// modifiers held ("+ctrl", "+shift", "+alt", "+meta"). Null for a modifier alone, a release, or anything else.
    /// </summary>
    public static string? Binding(InputEvent e)
    {
        if (e is InputEventKey k && (IsModifier(k.Keycode) || IsModifier(k.PhysicalKeycode)))
        {
            return null;
        }
        if (WheelKey.Binding(e) is not { } binding || e is not InputEventWithModifiers m)
        {
            return null;
        }
        return binding + (m.CtrlPressed ? "+ctrl" : "") + (m.ShiftPressed ? "+shift" : "") + (m.AltPressed ? "+alt" : "") + (m.MetaPressed ? "+meta" : "");
    }

    /// <summary>A bind's key as the player would say it: "Shift + 1", "Mouse 4".</summary>
    public static string Name(string binding)
    {
        string[] part = binding.Split('+');
        var name = new List<string>();
        foreach (string modifier in part.Skip(1))
        {
            name.Add(modifier switch { "ctrl" => "Ctrl", "shift" => "Shift", "alt" => "Alt", "meta" => OS.GetName() == "macOS" ? "Cmd" : "Win", _ => modifier });
        }
        name.Add(WheelKey.NameOf(part[0]));
        return string.Join(" + ", name);
    }

    /// <summary>Whether <paramref name="e"/> is exactly the wheel's key, which a bind can't take (Shift + it can: the bind goes first).</summary>
    public static bool OpensWheel(InputEvent e) => InputMap.HasAction(WheelKey.Action) && e.IsAction(WheelKey.Action, exactMatch: true);

    /// <summary>From the wheel's input: true when <paramref name="e"/> was a bind's, and its emote went.</summary>
    public static bool Try(NReactionWheel wheel, InputEvent e)
    {
        if (Listening || wheel.Visible || e is InputEventMouseMotion)
        {
            return false;
        }
        try
        {
            if (Binding(e) is not { } pressed || OpensWheel(e))
            {
                return false;
            }
            EmoteSettings.Bind? bind = EmoteSettings.Binds.FirstOrDefault(b => b.Key == pressed);
            if (bind == null || EmoteRegistry.Find(bind.Emote) is not { } emote)
            {
                return false;
            }
            // as the game's wheel: not while typing, and only where the wheel may open
            if (wheel.GetViewport().GuiGetFocusOwner() is TextEdit or LineEdit
                || NGame.Instance?.ReactionContainer is not { } container || !WheelPatches.MayOpen(container))
            {
                return false;
            }
            ulong now = Time.GetTicksMsec();
            if (now - _last >= Gap)
            {
                _last = now;
                EmoteNet.Send(emote, wheel.GetViewport().GetMousePosition());
            }
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"{ModEntry.LogTag} An emote bind didn't send ({ex.Message}).");
            return false;
        }
    }

    private static bool IsModifier(Key key) => key is Key.Shift or Key.Ctrl or Key.Alt or Key.Meta;
}
