using Godot;

namespace EmoteWheel.Settings;

/// <summary>
/// "On Screen": how big emotes show (a slider, in percent of the game's size) and the most on screen at once. Both are
/// applied by <see cref="Wheel.ReactionLayer"/> to whatever shows, from any source. The controls span the same width as
/// the key and reset buttons above, so the section's columns line up with Opening the Wheel's.
/// </summary>
internal sealed class ScreenSection
{
    private const float Width = 512f, Height = 64f, ValueWidth = 96f;

    private static readonly int[] Most = { 0, 4, 8, 12 };

    public Control Root { get; }

    public ScreenSection(SettingsTab.Templates t)
    {
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 0);

        rows.AddChild(Ui.Row(t, Text.Get("EW_SIZE"), out Label sizeNote, SizeSlider(t)));
        sizeNote.Text = Text.Get("EW_SIZE_DESCRIPTION");
        rows.AddChild(Ui.Line());

        int gap = 12;
        var size = new Vector2((Width - gap * (Most.Length - 1)) / Most.Length, Height);
        var most = new Choice(t, Most.Select(n => n == 0 ? Text.Get("EW_MOST_OFF") : n.ToString()).ToArray(),
            () => Math.Max(0, Array.IndexOf(Most, EmoteSettings.MostOnScreen)), i => EmoteSettings.MostOnScreen = Most[i],
            size, scale: 1f, framed: false, gap: gap);
        rows.AddChild(Ui.Row(t, Text.Get("EW_MOST"), out Label mostNote, most.Root));
        mostNote.Text = Text.Get("EW_MOST_DESCRIPTION");

        Root = Ui.Card(rows, padX: 0f, padY: 4f);
    }

    /// <summary>The size slider and its value: 50% to 200% in steps of 5. The mouse wheel over it scrolls the page instead.</summary>
    private static Control SizeSlider(SettingsTab.Templates t)
    {
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(Width, Height) };
        row.AddThemeConstantOverride("separation", 12);
        var slider = new HSlider
        {
            MinValue = EmoteSettings.SmallestSize,
            MaxValue = EmoteSettings.LargestSize,
            Step = 5,
            Value = EmoteSettings.EmoteSize,
            Scrollable = false,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        StyleBoxFlat Track(Color fill)
        {
            StyleBoxFlat box = Ui.Box(fill, Colors.Transparent, 4, 0f, 0);
            box.ContentMarginTop = box.ContentMarginBottom = 4f;
            return box;
        }
        slider.AddThemeStyleboxOverride("slider", Track(new Color(1f, 1f, 1f, 0.14f)));
        slider.AddThemeStyleboxOverride("grabber_area", Track(Ui.Gold with { A = 0.7f }));
        slider.AddThemeStyleboxOverride("grabber_area_highlight", Track(Ui.Gold));
        slider.AddThemeIconOverride("grabber", Dot(26, Ui.Gold));
        slider.AddThemeIconOverride("grabber_highlight", Dot(26, Ui.Cream));
        slider.AddThemeIconOverride("grabber_disabled", Dot(26, Ui.Faint));

        Label value = Ui.Text(t, "", 1f, Ui.Cream);
        value.CustomMinimumSize = new Vector2(ValueWidth, 0f);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        void Show() => value.Text = $"{(int)slider.Value}%";
        slider.ValueChanged += v =>
        {
            EmoteSettings.EmoteSize = (int)v;
            Show();
        };
        Show();

        row.AddChild(slider);
        row.AddChild(value);
        return row;
    }

    /// <summary>A round grabber, drawn, smooth at the edge.</summary>
    private static Texture2D Dot(int size, Color color)
    {
        Image image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x + 0.5f - r, y + 0.5f - r).Length();
                image.SetPixel(x, y, color with { A = color.A * Math.Clamp(r - 1f - d, 0f, 1f) });
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
