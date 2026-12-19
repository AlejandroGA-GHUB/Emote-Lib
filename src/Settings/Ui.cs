using Godot;

namespace EmoteWheel.Settings;

/// <summary>The settings tab's own pieces (cards, buttons, switches of a few options), in one look: the game's font, dark
/// panels, its gold.</summary>
internal static class Ui
{
    public static readonly Color Gold = new(0.94f, 0.82f, 0.52f), Ink = new(0.06f, 0.07f, 0.09f, 0.82f), Faint = new(1f, 1f, 1f, 0.14f),
        Cream = new(0.95f, 0.92f, 0.85f), Dim = new(0.8f, 0.82f, 0.82f, 0.85f), Dark = new(0.1f, 0.09f, 0.05f),
        Slate = new(0.24f, 0.35f, 0.38f), Wine = new(0.38f, 0.18f, 0.18f);

    public static StyleBoxFlat Box(Color fill, Color border, int corner, float pad = 0f, int borderWidth = 2)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border, AntiAliasing = true };
        box.SetBorderWidthAll(borderWidth);
        box.SetCornerRadiusAll(corner);
        box.ContentMarginLeft = box.ContentMarginRight = pad;
        box.ContentMarginTop = box.ContentMarginBottom = pad * 0.4f;
        return box;
    }

    public static Label Text(SettingsTab.Templates t, string text, float scale = 1f, Color? color = null, bool wrap = false)
    {
        Label label = SettingsTab.Label(t, text, scale);
        if (color is { } c)
        {
            label.AddThemeColorOverride("font_color", c);
        }
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
        return label;
    }

    /// <summary>A button in the tab's look. <paramref name="min"/> fixes its size, so buttons side by side match.</summary>
    public static Button Button(SettingsTab.Templates t, string text, Action pressed, float scale = 0.85f, Vector2? min = null)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            CustomMinimumSize = min ?? Vector2.Zero,
        };
        button.AddThemeFontOverride("font", t.Font);
        button.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(t.FontSize * scale));
        Plain(button);
        button.Pressed += pressed;
        return button;
    }

    /// <summary>The usual look: dark, a gold edge that brightens under the mouse.</summary>
    public static void Plain(Button button)
    {
        button.AddThemeStyleboxOverride("normal", Box(Ink, Gold with { A = 0.55f }, 8, 16f));
        button.AddThemeStyleboxOverride("hover", Box(Ink with { A = 0.95f }, Gold, 8, 16f));
        button.AddThemeStyleboxOverride("pressed", Box(new Color(0.12f, 0.1f, 0.06f, 0.95f), Gold, 8, 16f));
        button.AddThemeStyleboxOverride("disabled", Box(Ink with { A = 0.4f }, Faint, 8, 16f));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        Paint(button, Cream, Gold);
    }

    /// <summary>Filled in <paramref name="fill"/> whatever the mouse does: the chosen one of a few.</summary>
    public static void Chosen(Button button, Color fill, Color ink)
    {
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            button.AddThemeStyleboxOverride(state, Box(fill, fill, 7, 14f));
        }
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        Paint(button, ink, ink);
    }

    /// <summary>No box until the mouse is over it: the ones not chosen.</summary>
    public static void Unchosen(Button button)
    {
        var none = Box(Colors.Transparent, Colors.Transparent, 7, 14f);
        button.AddThemeStyleboxOverride("normal", none);
        button.AddThemeStyleboxOverride("disabled", none);
        button.AddThemeStyleboxOverride("hover", Box(Faint with { A = 0.08f }, Faint, 7, 14f));
        button.AddThemeStyleboxOverride("pressed", Box(Faint with { A = 0.12f }, Gold with { A = 0.6f }, 7, 14f));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        Paint(button, Dim, Cream);
    }

    private static void Paint(Button button, Color ink, Color hover)
    {
        button.AddThemeColorOverride("font_color", ink);
        button.AddThemeColorOverride("font_hover_color", hover);
        button.AddThemeColorOverride("font_pressed_color", hover);
        button.AddThemeColorOverride("font_focus_color", ink);
        button.AddThemeColorOverride("font_hover_pressed_color", hover);
        button.AddThemeColorOverride("font_disabled_color", new Color(1f, 1f, 1f, 0.3f));
    }

    /// <summary>A dark rounded panel holding <paramref name="content"/>.</summary>
    public static PanelContainer Card(Control content, Color? border = null, float padX = 22f, float padY = 16f)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        StyleBoxFlat box = Box(Ink with { A = 0.55f }, border ?? Faint, 10, 0f, 1);
        box.ContentMarginLeft = box.ContentMarginRight = padX;
        box.ContentMarginTop = box.ContentMarginBottom = padY;
        card.AddThemeStyleboxOverride("panel", box);
        card.AddChild(content);
        return card;
    }

    /// <summary>A line of a settings card: its name and a note under it on the left, <paramref name="control"/> on the right.</summary>
    public static Control Row(SettingsTab.Templates t, string title, out Label note, Control control)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 24);
        var left = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        left.AddThemeConstantOverride("separation", 4);
        left.AddChild(Text(t, title, 1.08f, Cream));
        note = Text(t, "", 0.82f, Dim, wrap: true);
        left.AddChild(note);
        row.AddChild(left);
        control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(control);
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        margin.AddChild(row);
        return margin;
    }

    public static Control Line() => new ColorRect { Color = Faint with { A = 0.1f }, CustomMinimumSize = new Vector2(0f, 1f), MouseFilter = Control.MouseFilterEnum.Ignore };
}

/// <summary>
/// A few options side by side, one chosen (On / Off / Muted; Hold / Tap to Toggle). Framed, they sit in one dark strip;
/// unframed, each is a button of its own, the ones not chosen outlined like any other.
/// </summary>
internal sealed class Choice
{
    private readonly Button[] _buttons;
    private readonly Func<int> _get;
    private readonly (Color Fill, Color Ink)[] _looks;
    private readonly bool _framed;

    public Control Root { get; }

    public Choice(SettingsTab.Templates t, string[] labels, Func<int> get, Action<int> set, Vector2 min, (Color, Color)[]? looks = null, float scale = 0.78f, bool framed = true, int gap = 4)
    {
        _get = get;
        _framed = framed;
        _looks = looks ?? labels.Select(_ => (Ui.Gold, Ui.Dark)).ToArray();
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", gap);
        _buttons = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            _buttons[i] = Ui.Button(t, labels[i], () =>
            {
                set(index);
                Refresh();
            }, scale, min);
            row.AddChild(_buttons[i]);
        }
        if (!framed)
        {
            row.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            Root = row;
            Refresh();
            return;
        }
        var frame = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        StyleBoxFlat box = Ui.Box(Ui.Ink with { A = 0.7f }, Ui.Faint, 10, 0f, 1);
        box.SetContentMarginAll(4f);
        frame.AddThemeStyleboxOverride("panel", box);
        frame.AddChild(row);
        Root = frame;
        Refresh();
    }

    public void Refresh()
    {
        int on = _get();
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (i == on)
            {
                Ui.Chosen(_buttons[i], _looks[i].Fill, _looks[i].Ink);
            }
            else if (_framed)
            {
                Ui.Unchosen(_buttons[i]);
            }
            else
            {
                Ui.Plain(_buttons[i]);
            }
        }
    }
}
