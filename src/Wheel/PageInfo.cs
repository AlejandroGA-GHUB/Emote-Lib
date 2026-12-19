using Godot;

namespace EmoteWheel.Wheel;

/// <summary>Under the wheel: the page's name and a dot per page, with the current one lit. Hidden with only one page.</summary>
internal sealed class PageInfo
{
    private readonly Control _root;
    private readonly Label _name;
    private readonly Control _dots;
    private int _index, _count;

    public PageInfo(Control wheel)
    {
        _root = new Control { Name = "EmoteWheelPageInfo", MouseFilter = Control.MouseFilterEnum.Ignore };
        _name = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        if (Settings.SettingsTab.LocaleFont() is { } font)
        {
            _name.AddThemeFontOverride("font", font);
        }
        _name.AddThemeFontSizeOverride("font_size", 26);
        _name.AddThemeColorOverride("font_color", new Color(0.98f, 0.93f, 0.84f));
        _name.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.04f, 0.06f, 0.95f));
        _name.AddThemeConstantOverride("outline_size", 10);
        _dots = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _dots.Draw += DrawDots;
        _root.AddChild(_name);
        _root.AddChild(_dots);
        wheel.AddChild(_root);
        Vector2 size = wheel.Size;
        _root.Position = new Vector2(0f, size.Y + 6f);
        _root.Size = new Vector2(size.X, 60f);
        _name.Position = Vector2.Zero;
        _name.Size = new Vector2(size.X, 34f);
        _dots.Position = new Vector2(size.X * 0.5f, 46f);
    }

    public void Show(string name, int index, int count)
    {
        _index = index;
        _count = count;
        _root.Visible = count > 1;
        _name.Text = name;
        _dots.QueueRedraw();
    }

    private void DrawDots()
    {
        if (_count < 2)
        {
            return;
        }
        Color on = new(0.98f, 0.93f, 0.84f), off = on with { A = 0.4f }, shade = new(0f, 0f, 0f, 0.6f);
        const float gap = 18f;
        float x0 = -(gap * (_count - 1)) * 0.5f;
        for (int i = 0; i < _count; i++)
        {
            var at = new Vector2(x0 + i * gap, 0f);
            bool lit = i == _index;
            _dots.DrawCircle(at, lit ? 7f : 5.5f, shade, antialiased: true);
            _dots.DrawCircle(at, lit ? 5.5f : 4f, lit ? on : off, antialiased: true);
        }
        // scroll hint: small arrows either side
        float ax = -x0 + gap;
        _dots.DrawColoredPolygon(new Vector2[] { new(-ax - 6f, 0f), new(-ax + 2f, -6f), new(-ax + 2f, 6f) }, off);
        _dots.DrawColoredPolygon(new Vector2[] { new(ax + 6f, 0f), new(ax - 2f, -6f), new(ax - 2f, 6f) }, off);
    }
}
