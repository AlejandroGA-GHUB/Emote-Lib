using EmoteWheel.Settings;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Wheel;

/// <summary>
/// The key that opens the wheel. The game opens it on its "react_wheel" input action (V) and has no way to change it;
/// here the action's keyboard and mouse events are swapped for the player's choice, which any key or mouse button but
/// the left one and the scroll wheel can be. Controller bindings on the action are left alone.
/// </summary>
internal static class WheelKey
{
    public static readonly StringName Action = "react_wheel";

    private static InputEvent[]? _game;

    /// <summary>Put the player's binding on the action (or the game's own back). Safe to call again.</summary>
    public static void Apply()
    {
        try
        {
            if (!InputMap.HasAction(Action))
            {
                return;
            }
            _game ??= Ours(InputMap.ActionGetEvents(Action)).ToArray();
            foreach (InputEvent e in Ours(InputMap.ActionGetEvents(Action)).ToList())
            {
                InputMap.ActionEraseEvent(Action, e);
            }
            InputEvent[] now = Event(EmoteSettings.WheelKey) is { } mine ? new[] { mine } : _game;
            foreach (InputEvent e in now)
            {
                InputMap.ActionAddEvent(Action, e);
            }
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} The wheel's key is left to the game ({e.Message}).");
        }
    }

    /// <summary>A key press or a mouse button that may open the wheel, as a saved binding; null for anything else.</summary>
    public static string? Binding(InputEvent e) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } k when Physical(k) != Key.None => $"key:{(long)Physical(k)}",
        InputEventMouseButton { Pressed: true } m when m.ButtonIndex is not (MouseButton.Left or MouseButton.WheelUp or MouseButton.WheelDown
            or MouseButton.WheelLeft or MouseButton.WheelRight or MouseButton.None) => $"mouse:{(long)m.ButtonIndex}",
        _ => null,
    };

    /// <summary>What opens the wheel now, as the player would say it: "V", "Mouse 4".</summary>
    public static string Current() =>
        InputMap.HasAction(Action) && Ours(InputMap.ActionGetEvents(Action)).FirstOrDefault() is { } e ? Name(e) : "V";

    /// <summary>The game's own key, for "Reset to V".</summary>
    public static string Default() => _game?.FirstOrDefault() is { } e ? Name(e) : "V";

    /// <summary>A saved binding as the player would say it ("V", "Mouse 4"); "" if it isn't one.</summary>
    public static string NameOf(string binding) => Event(binding) is { } e ? Name(e) : "";

    private static IEnumerable<InputEvent> Ours(IEnumerable<InputEvent> events) => events.Where(e => e is InputEventKey or InputEventMouseButton);

    private static Key Physical(InputEventKey k) => k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;

    private static InputEvent? Event(string binding)
    {
        string[] part = binding.Split(':');
        if (part.Length != 2 || !long.TryParse(part[1], out long code) || code <= 0)
        {
            return null;
        }
        return part[0] switch
        {
            "key" => new InputEventKey { PhysicalKeycode = (Key)code },
            "mouse" => new InputEventMouseButton { ButtonIndex = (MouseButton)code },
            _ => null,
        };
    }

    private static string Name(InputEvent e) => e switch
    {
        InputEventKey k => KeyName(k.PhysicalKeycode != Key.None ? DisplayServer.KeyboardGetLabelFromPhysical(k.PhysicalKeycode) : k.Keycode),
        InputEventMouseButton { ButtonIndex: MouseButton.Middle } => Text.Get("EW_MOUSE_MIDDLE"),
        InputEventMouseButton { ButtonIndex: MouseButton.Right } => Text.Get("EW_MOUSE_RIGHT"),
        InputEventMouseButton { ButtonIndex: MouseButton.Xbutton1 } => Text.Get("EW_MOUSE_N", 4),
        InputEventMouseButton { ButtonIndex: MouseButton.Xbutton2 } => Text.Get("EW_MOUSE_N", 5),
        InputEventMouseButton m => Text.Get("EW_MOUSE_N", (long)m.ButtonIndex),
        _ => e.AsText(),
    };

    /// <summary>What's printed on the key, as the keyboard's layout has it: "[" rather than "BracketLeft"; names for the rest.</summary>
    private static string KeyName(Key key)
    {
        long code = (long)key;
        return code is > 32 and < 0x7F ? ((char)code).ToString().ToUpperInvariant() : OS.GetKeycodeString(key);
    }
}
