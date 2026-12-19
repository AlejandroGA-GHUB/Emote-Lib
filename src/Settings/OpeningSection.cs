using EmoteWheel.Wheel;
using Godot;

namespace EmoteWheel.Settings;

/// <summary>
/// "Opening the Wheel": the key that opens it (any key or mouse button: click the box, then press it), whether it's held
/// or tapped open, and whether every pack gets its pages.
/// </summary>
internal sealed class OpeningSection
{
    /// <summary>
    /// The key box and the reset button share this size, so they sit as a pair; Hold and Tap to Toggle sit under them at the
    /// same size, and the pages tickbox under the reset button.
    /// </summary>
    private static readonly Vector2 KeySize = new(250f, 64f);

    private const int Gap = 12;

    private readonly SettingsTab.Templates _t;
    private readonly Button _key, _reset;
    private readonly Label _keyNote, _modeNote;
    private bool _listening;

    public Control Root { get; }

    public OpeningSection(SettingsTab.Templates t, Control packPagesTick)
    {
        _t = t;
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 0);

        // the key
        _key = Ui.Button(t, "", Click, 1f, KeySize);
        _key.FocusMode = Control.FocusModeEnum.All;   // keys reach the box while it listens
        _key.GuiInput += KeyInput;
        _key.FocusExited += () => Stop();
        _reset = Ui.Button(t, "", Reset, 1f, KeySize);
        foreach (Button pair in new[] { _key, _reset })
        {
            // exactly the same size whatever they say: a long name is cut short rather than widening one
            pair.ClipText = true;
            pair.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            pair.Size = KeySize;
        }
        var keys = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        keys.AddThemeConstantOverride("separation", Gap);
        keys.AddChild(_key);
        keys.AddChild(_reset);
        rows.AddChild(Row(Text.Get("EW_KEY"), out _keyNote, keys));
        rows.AddChild(Ui.Line());

        // hold or tap
        var mode = new Choice(t, new[] { Text.Get("EW_HOLD"), Text.Get("EW_TOGGLE") }, () => (int)EmoteSettings.Open, i =>
        {
            EmoteSettings.Open = (EmoteSettings.OpenMode)i;
            ShowMode();
        }, KeySize, scale: 1f, framed: false, gap: Gap);
        rows.AddChild(Row(Text.Get("EW_HOW"), out _modeNote, mode.Root));
        rows.AddChild(Ui.Line());

        // a page for every pack
        rows.AddChild(Row(Text.Get("EW_PACK_PAGES"), out Label pagesNote, UnderReset(packPagesTick)));
        pagesNote.Text = Text.Get("EW_PACK_PAGES_DESCRIPTION");

        Root = Ui.Card(rows, padX: 0f, padY: 4f);
        ShowKey();
        ShowMode();
    }

    /// <summary>
    /// The two key-sized columns, <paramref name="tick"/> centred in the second (under the reset button). A game tickbox
    /// draws its box off its own middle, so the box itself (its "TickboxVisuals") is what gets centred.
    /// </summary>
    private static Control UnderReset(Control tick)
    {
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", Gap);
        columns.AddChild(new Control { CustomMinimumSize = new Vector2(KeySize.X, 0f), MouseFilter = Control.MouseFilterEnum.Ignore });
        var holder = new Control { CustomMinimumSize = KeySize, MouseFilter = Control.MouseFilterEnum.Ignore };
        Vector2 size = tick.Size;
        tick.SetAnchorsPreset(Control.LayoutPreset.TopLeft);   // placed by hand below, whatever row it was copied from
        if (size != Vector2.Zero)
        {
            tick.Size = size;
        }
        holder.AddChild(tick);
        void Place()
        {
            if (!GodotObject.IsInstanceValid(tick) || !tick.IsInsideTree())
            {
                return;
            }
            Control? box = tick.GetNodeOrNull<Control>("%TickboxVisuals") ?? tick.FindChild("TickboxVisuals", true, false) as Control;
            Vector2 middle = box == null ? tick.Size * 0.5f : tick.GetGlobalTransform().AffineInverse() * box.GetGlobalTransform() * (box.Size * 0.5f);
            tick.Position = holder.Size * 0.5f - middle;
        }
        holder.Resized += Place;
        holder.Ready += () => Callable.From(Place).CallDeferred();
        holder.VisibilityChanged += () => Callable.From(Place).CallDeferred();
        columns.AddChild(holder);
        return columns;
    }

    private Control Row(string title, out Label note, Control control) => Ui.Row(_t, title, out note, control);

    private void ShowKey()
    {
        _key.Text = _listening ? Text.Get("EW_KEY_PRESS") : WheelKey.Current();
        if (_listening)
        {
            Ui.Chosen(_key, Ui.Gold, Ui.Dark);
        }
        else
        {
            Ui.Plain(_key);
        }
        _keyNote.Text = Text.Get(_listening ? "EW_KEY_LISTENING" : "EW_KEY_DESCRIPTION");
        _reset.Text = Text.Get("EW_KEY_RESET", WheelKey.Default());
        _reset.Disabled = EmoteSettings.WheelKey == "";
    }

    private void ShowMode() =>
        _modeNote.Text = Text.Get(EmoteSettings.Open == EmoteSettings.OpenMode.Toggle ? "EW_TOGGLE_DESCRIPTION" : "EW_HOLD_DESCRIPTION");

    /// <summary>A click on the box starts listening; another one, while it listens, leaves the key as it was.</summary>
    private void Click()
    {
        if (_listening)
        {
            Stop();
            return;
        }
        _listening = true;
        _key.GrabFocus();
        ShowKey();
    }

    private void Stop()
    {
        if (!_listening)
        {
            return;
        }
        _listening = false;
        if (_key.HasFocus())
        {
            _key.ReleaseFocus();
        }
        ShowKey();
    }

    /// <summary>
    /// While listening, the next key or mouse button (over the box) is the wheel's. Everything is kept from the game
    /// meanwhile, so Esc cancels here instead of closing Settings.
    /// </summary>
    private void KeyInput(InputEvent e)
    {
        if (!_listening || e is InputEventMouseMotion)
        {
            return;
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left })
        {
            return;   // the box's own click: Click() decides
        }
        _key.AcceptEvent();
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            Stop();
            return;
        }
        if (WheelKey.Binding(e) is { } binding)
        {
            EmoteSettings.WheelKey = binding;
            WheelKey.Apply();
            Stop();
        }
    }

    private void Reset()
    {
        Stop();
        EmoteSettings.WheelKey = "";
        WheelKey.Apply();
        ShowKey();
    }
}
