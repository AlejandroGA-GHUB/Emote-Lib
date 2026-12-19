using EmoteWheel.Emotes;
using Godot;

namespace EmoteWheel.Settings;

/// <summary>
/// "Packs": every pack as a card, two to a row, grouped by where it comes from (the game, bundled with EmoteLib, the
/// mods you have on). Each card shows a few of its emotes, its On / Off / Muted choice side by side, and opens to show
/// them all. Above: how many are in each state, a filter by state, and what the three states mean, said once.
/// </summary>
internal sealed class PackList
{
    private const float Face = 58f, OnFace = 50f, Overlap = 20f, Cell = 66f, OnCell = 56f;

    /// <summary>A card shows this many of its emotes at most; the builder below has the rest.</summary>
    private const int MostShown = 120;

    private static readonly (Color, Color)[] Looks = { (Ui.Gold, Ui.Dark), (Ui.Slate, Ui.Cream), (Ui.Wine, Ui.Cream) };

    private enum From
    {
        Game,
        Bundled,
        Mods,
    }

    private readonly SettingsTab.Templates _t;
    private readonly List<Card> _cards = new();
    private readonly List<(From From, Control Group, Control? Empty)> _groups = new();
    private readonly Label _summary, _none;
    private int _filter;   // 0 all, else 1 + the PackMode shown

    public Control Root { get; }

    public PackList(SettingsTab.Templates t)
    {
        _t = t;
        var root = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 16);

        // how many, and the filter
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 16);
        _summary = Ui.Text(t, "", 0.88f, Ui.Dim);
        _summary.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _summary.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_summary);
        string[] filters = { Text.Get("EW_ALL"), Text.Get("EW_ON"), Text.Get("EW_OFF"), Text.Get("EW_MUTED") };
        top.AddChild(new Choice(t, filters, () => _filter, i =>
        {
            _filter = i;
            Update();
        }, new Vector2(124f, 54f), scale: 0.86f).Root);
        root.AddChild(top);

        // the three states, said once
        var legend = new HFlowContainer();
        legend.AddThemeConstantOverride("h_separation", 28);
        legend.AddThemeConstantOverride("v_separation", 8);
        string[] names = { Text.Get("EW_ON"), Text.Get("EW_OFF"), Text.Get("EW_MUTED") };
        string[] meanings = { Text.Get("EW_LEGEND_ON"), Text.Get("EW_LEGEND_OFF"), Text.Get("EW_LEGEND_MUTED") };
        for (int i = 0; i < 3; i++)
        {
            var item = new HBoxContainer();
            item.AddThemeConstantOverride("separation", 10);
            var chip = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            StyleBoxFlat box = Ui.Box(Looks[i].Item1, Looks[i].Item1, 6, 10f, 0);
            box.ContentMarginTop = box.ContentMarginBottom = 2f;
            chip.AddThemeStyleboxOverride("panel", box);
            chip.AddChild(Ui.Text(t, names[i], 0.8f, Looks[i].Item2));
            item.AddChild(chip);
            Label meaning = Ui.Text(t, meanings[i], 0.82f, Ui.Dim);
            meaning.VerticalAlignment = VerticalAlignment.Center;
            item.AddChild(meaning);
            legend.AddChild(item);
        }
        root.AddChild(Ui.Card(legend, padX: 18f, padY: 12f));

        // the groups
        var byFrom = EmoteRegistry.Packs.GroupBy(Where).ToDictionary(g => g.Key, g => g.ToList());
        foreach (From from in new[] { From.Game, From.Bundled, From.Mods })
        {
            List<EmotePack> packs = byFrom.TryGetValue(from, out var list) ? list : new List<EmotePack>();
            if (packs.Count == 0 && from != From.Mods)
            {
                continue;
            }
            var group = new VBoxContainer();
            group.AddThemeConstantOverride("separation", 10);
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 16);
            head.AddChild(Ui.Text(t, Text.Get($"EW_GROUP_{from.ToString().ToUpperInvariant()}"), 1.05f, Ui.Gold));
            Label sub = Ui.Text(t, Text.Get($"EW_GROUP_{from.ToString().ToUpperInvariant()}_SUB"), 0.82f, Ui.Dim, wrap: true);
            sub.VerticalAlignment = VerticalAlignment.Center;
            head.AddChild(sub);
            group.AddChild(head);
            var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", 14);
            grid.AddThemeConstantOverride("v_separation", 14);
            foreach (EmotePack pack in packs)
            {
                var card = new Card(this, pack, from);
                _cards.Add(card);
                grid.AddChild(card.Root);
            }
            group.AddChild(grid);
            Control? empty = null;
            if (from == From.Mods)
            {
                empty = Ui.Card(Ui.Text(t, Text.Get("EW_GROUP_MODS_EMPTY"), 0.82f, Ui.Dim, wrap: true), Ui.Faint, 18f, 14f);
                group.AddChild(empty);
            }
            root.AddChild(group);
            _groups.Add((from, group, empty));
        }
        _none = Ui.Text(t, "", 0.85f, Ui.Dim);
        root.AddChild(_none);

        Root = root;
        Update();
    }

    private static From Where(EmotePack pack) =>
        pack.Id == Sources.GameSource.PackId ? From.Game : pack.Bundled ? From.Bundled : From.Mods;

    /// <summary>The counts, which cards the filter shows, and which groups still have one.</summary>
    private void Update()
    {
        int[] counts = new int[3];
        foreach (Card card in _cards)
        {
            counts[(int)EmoteSettings.Mode(card.Pack)]++;
            card.Root.Visible = _filter == 0 || (int)EmoteSettings.Mode(card.Pack) == _filter - 1;
        }
        _summary.Text = Text.Get("EW_PACKS_SUMMARY", counts[0], counts[1], counts[2]);
        bool any = false;
        foreach (var (from, group, empty) in _groups)
        {
            bool shown = _cards.Any(c => c.From == from && c.Root.Visible);
            bool none = !_cards.Any(c => c.From == from);
            if (empty != null)
            {
                empty.Visible = none && _filter == 0;
            }
            group.Visible = shown || (none && _filter == 0);
            any |= shown;
        }
        _none.Visible = !any && _filter != 0;
        if (_filter != 0)
        {
            _none.Text = Text.Get("EW_NONE_SHOWN", Text.Get(new[] { "", "EW_ON", "EW_OFF", "EW_MUTED" }[_filter]).ToLowerInvariant());
        }
    }

    /// <summary>One pack's card.</summary>
    private sealed class Card
    {
        private readonly PackList _list;
        private readonly SettingsTab.Templates _t;
        private readonly PanelContainer _panel;
        private readonly Choice _choice;
        private readonly Button _more;
        private HFlowContainer? _all;
        private VBoxContainer _body = null!;

        public Card(PackList list, EmotePack pack, From from)
        {
            _list = list;
            _t = list._t;
            Pack = pack;
            From = from;
            var body = new VBoxContainer();
            body.AddThemeConstantOverride("separation", 6);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 14);
            top.AddChild(Faces(pack));
            var names = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            names.AddThemeConstantOverride("separation", 0);
            Label name = Ui.Text(_t, pack.Name, 1.02f, Ui.Cream);
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            name.ClipText = true;
            names.AddChild(name);
            names.AddChild(Ui.Text(_t, Meta(pack, from), 0.78f, Ui.Dim, wrap: true));
            top.AddChild(names);
            body.AddChild(top);

            // its choice, and the way to see all of it
            // a flow, so a language with longer words puts "Show Emotes" on a line of its own rather than widen the card
            var bottom = new HFlowContainer();
            bottom.AddThemeConstantOverride("h_separation", 12);
            bottom.AddThemeConstantOverride("v_separation", 8);
            _choice = new Choice(_t, new[] { Text.Get("EW_ON"), Text.Get("EW_OFF"), Text.Get("EW_MUTED") }, () => (int)EmoteSettings.Mode(pack), i =>
            {
                EmoteSettings.SetMode(pack, (EmoteSettings.PackMode)i);
                Look();
                _list.Update();
            }, new Vector2(116f, 54f), Looks, 0.86f);
            bottom.AddChild(_choice.Root);
            bottom.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
            _more = new Button
            {
                Flat = true,
                FocusMode = Control.FocusModeEnum.None,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            _more.AddThemeFontOverride("font", _t.Font);
            _more.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(_t.FontSize * 0.8f));
            _more.AddThemeColorOverride("font_color", Ui.Gold);
            _more.AddThemeColorOverride("font_hover_color", Ui.Cream);
            _more.AddThemeColorOverride("font_pressed_color", Ui.Cream);
            _more.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            _more.Pressed += Open;
            bottom.AddChild(_more);
            body.AddChild(bottom);
            _body = body;

            _panel = Ui.Card(body, padX: 18f, padY: 12f);
            Root = _panel;
            ShowMore();
            Look();
        }

        public EmotePack Pack { get; }

        public From From { get; }

        public Control Root { get; }

        private static string Meta(EmotePack pack, From from)
        {
            string count = pack.Emotes.Count == 1 ? Text.Get("EW_EMOTES_ONE") : Text.Get("EW_EMOTES_N", pack.Emotes.Count);
            if (from != From.Mods)
            {
                return count;
            }
            string source = pack.SourceKey != null ? Text.Get(pack.SourceKey, pack.Name) : pack.Source;
            return pack.OffByDefault ? $"{count}  ·  {source}. {Text.Get("EW_FOUND_NOTE")}" : $"{count}  ·  {source}";
        }

        /// <summary>Its first three emotes, overlapping, as a face for the pack.</summary>
        private static Control Faces(EmotePack pack)
        {
            List<Emote> faces = pack.Emotes.Take(3).ToList();
            var holder = new Control
            {
                CustomMinimumSize = new Vector2(Face + Math.Max(0, faces.Count - 1) * (Face - Overlap), Face),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            for (int i = faces.Count - 1; i >= 0; i--)
            {
                var face = new Control { Position = new Vector2(i * (Face - Overlap), 0f), Size = new Vector2(Face, Face), MouseFilter = Control.MouseFilterEnum.Ignore };
                face.Draw += () =>
                {
                    face.DrawCircle(Vector2.One * Face * 0.5f, Face * 0.5f, new Color(0.09f, 0.11f, 0.13f), antialiased: true);
                    face.DrawArc(Vector2.One * Face * 0.5f, Face * 0.5f - 1f, 0f, Mathf.Tau, 48, Ui.Faint, 2f, antialiased: true);
                };
                EmoteView view = faces[i].Visual.Create(OnFace);
                view.Root.Position = Vector2.One * Face * 0.5f;
                face.AddChild(view.Root);
                holder.AddChild(face);
            }
            return holder;
        }

        /// <summary>On cards have a gold edge; muted ones are dimmed.</summary>
        private void Look()
        {
            EmoteSettings.PackMode mode = EmoteSettings.Mode(Pack);
            StyleBoxFlat box = Ui.Box(Ui.Ink with { A = 0.55f }, mode == EmoteSettings.PackMode.On ? Ui.Gold with { A = 0.45f } : Ui.Faint, 10, 0f, 1);
            box.ContentMarginLeft = box.ContentMarginRight = 18f;
            box.ContentMarginTop = box.ContentMarginBottom = 12f;
            _panel.AddThemeStyleboxOverride("panel", box);
            _panel.Modulate = mode == EmoteSettings.PackMode.Muted ? new Color(1f, 1f, 1f, 0.62f) : Colors.White;
            _choice.Refresh();
        }

        private void ShowMore() =>
            _more.Text = _all is { Visible: true } ? Text.Get("EW_HIDE_EMOTES") : Text.Get("EW_SHOW_EMOTES", Pack.Emotes.Count);

        /// <summary>Every emote of the pack, made the first time it's asked for; each plays while the mouse is on it.</summary>
        private void Open()
        {
            if (_all == null)
            {
                _all = new HFlowContainer();
                _all.AddThemeConstantOverride("h_separation", 6);
                _all.AddThemeConstantOverride("v_separation", 6);
                foreach (Emote emote in Pack.Emotes.Take(MostShown))
                {
                    _all.AddChild(Tile(emote));
                }
                if (Pack.Emotes.Count > MostShown)
                {
                    Label more = Ui.Text(_t, Text.Get("EW_MORE_IN_BUILDER", Pack.Emotes.Count - MostShown), 0.78f, Ui.Dim);
                    more.VerticalAlignment = VerticalAlignment.Center;
                    more.CustomMinimumSize = new Vector2(0f, Cell);
                    _all.AddChild(more);
                }
                _body.AddChild(_all);
            }
            else
            {
                _all.Visible = !_all.Visible;
            }
            ShowMore();
        }

        private Control Tile(Emote emote)
        {
            var tile = new Control
            {
                CustomMinimumSize = new Vector2(Cell, Cell),
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseForcePassScrollEvents = true,
                TooltipText = emote.Name,
            };
            EmoteView view = emote.Visual.Create(OnCell);
            view.Root.Position = Vector2.One * Cell * 0.5f;
            tile.AddChild(view.Root);
            bool hover = false;
            tile.Draw += () => tile.DrawStyleBox(Ui.Box(hover ? Ui.Ink with { A = 0.95f } : Ui.Ink with { A = 0.6f }, hover ? Ui.Gold : Ui.Faint, 8), new Rect2(Vector2.Zero, tile.Size));
            tile.MouseEntered += () =>
            {
                hover = true;
                view.Time = 0f;
                view.Playing = true;
                tile.QueueRedraw();
            };
            tile.MouseExited += () =>
            {
                hover = false;
                view.Playing = false;
                tile.QueueRedraw();
            };
            return tile;
        }
    }
}
