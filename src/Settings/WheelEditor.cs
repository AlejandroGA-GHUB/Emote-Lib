using EmoteWheel.Emotes;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Settings;

/// <summary>
/// Building your own wheels: on the left the wheel being edited (a copy of the game's own wheel, so it looks as it will), on the right
/// every emote EmoteLib found, grouped by pack, in a list that scrolls on its own. Drag an emote onto a slot, or pick a
/// slot and then an emote (the next slot is picked for you); drag one slot onto another to swap them; right-click a slot
/// to empty it. Hovering an emote plays it and names it. Under the wheel, emote binds: a key that sends one emote with
/// no wheel, filled the same ways (a slot dragged onto a bind is copied, the wheel keeps it). Changes save as you make them.
/// </summary>
internal sealed class WheelEditor
{
    private const float WheelSize = 420f, CellSize = 84f, OnCell = 66f;

    /// <summary>
    /// As on the game's wheel: an emote's size on its slice and how far out from the slice's middle it sits
    /// (<see cref="Wheel.WheelPatches"/>), how far the slice pointed at moves out, and the slices' tints.
    /// </summary>
    private const float OnWheel = 126f, Outward = 14f, Push = 25f;

    private static readonly Color Rest = new("e0f9ff40"), Lit = new("c2f3ffc0"), Hovered = new("e0f9ff78");

    private static readonly AccessTools.FieldRef<NReactionWheelWedge, Vector2> Home = AccessTools.FieldRefAccess<NReactionWheelWedge, Vector2>("_defaultPosition");

    /// <summary>The emote list's height: well past the wheel, so a big pack shows a good part of itself.</summary>
    private const float ListHeight = 700f;

    /// <summary>A pack with more emotes than this lists them a group at a time, each made only when it's opened.</summary>
    private const int OpenUpTo = 120;

    /// <summary>How far one notch of the mouse wheel scrolls the list, and how far the mouse moves before a press drags.</summary>
    private const float ScrollStep = 110f, DragAfter = 8f, Dragged = 84f;

    private static readonly Color Gold = Ui.Gold, Ink = Ui.Ink, Faint = Ui.Faint;

    private readonly SettingsTab.Templates _t;
    private readonly List<string[]> _wheels;
    private readonly Slot[] _slots = new Slot[EmoteSettings.Slots];
    private readonly Label _title, _hint;
    private readonly Button _prev, _next, _delete;
    private readonly ScrollContainer _scroll;
    private readonly Control _stage;
    private int _current, _selected, _hover = -1;

    /// <summary>Where the wheel's middle is on <see cref="_stage"/>, and the ring a slot can be picked in.</summary>
    private Vector2 _middle;
    private float _hole, _reach;

    /// <summary>The character's marker in the middle, as the game shows it, pointing at the picked slot (if the game has one).</summary>
    private TextureRect? _marker;
    private Vector2 _markerHome;

    /// <summary>A press on an emote or a slot that may become a drag: what it holds, the slot it came from (if one).</summary>
    private sealed class Press
    {
        public Emote? Emote;
        public int From = -1;
        public Vector2 At;
        public EmoteView? Ghost;
    }

    private Press? _press;

    /// <summary>The slot a dragged emote would land in, lit while it's over one; -1 otherwise.</summary>
    private int _target = -1;

    private float _scrollTo;
    private Tween? _scrollTween;

    /// <summary>An emote bind's tile: its emote (a socket to drop on), its key, a cross to remove it.</summary>
    private const float BindWidth = 128f, BindHeight = 92f, OnBind = 70f, BindKeyHeight = 46f;

    private readonly List<BindTile> _tiles = new();
    private readonly HFlowContainer _bindFlow;
    private readonly Control _addBind;

    /// <summary>The bind picked to take the next emote clicked (the wheel's slot isn't, meanwhile); the one waiting for a key.</summary>
    private BindTile? _picked, _listening;

    /// <summary>What a dragged emote would land on, among the binds: a bind, or the add tile.</summary>
    private BindTile? _over;
    private bool _overAdd;

    public Control Root { get; }

    public WheelEditor(SettingsTab.Templates t)
    {
        _t = t;
        _wheels = EmoteSettings.Wheels;

        var root = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 14);
        var margin = new MarginContainer { Name = "EmoteWheelEditor", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_left", t.Row.GetThemeConstant("margin_left"));
        margin.AddThemeConstantOverride("margin_right", t.Row.GetThemeConstant("margin_right"));
        margin.AddThemeConstantOverride("margin_bottom", 40);
        margin.AddChild(root);
        Root = margin;

        // the bar: which wheel, turning between them, adding and deleting
        var bar = new HBoxContainer();
        bar.AddThemeConstantOverride("separation", 10);
        // turning between wheels sits right over the wheel, its name centred on it
        var turn = new HBoxContainer { CustomMinimumSize = new Vector2(WheelSize, 0f) };
        turn.AddThemeConstantOverride("separation", 10);
        _prev = Button("◀", () => Turn(-1));
        _title = SettingsTab.Label(t, "", 1.05f);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _next = Button("▶", () => Turn(1));
        _prev.CustomMinimumSize = _next.CustomMinimumSize = new Vector2(72f, 0f);
        turn.AddChild(_prev);
        turn.AddChild(_title);
        turn.AddChild(_next);
        bar.AddChild(turn);
        bar.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        bar.AddChild(Button(Text.Get("EW_NEW_WHEEL"), NewWheel));
        _delete = Button(Text.Get("EW_DELETE_WHEEL"), DeleteWheel);
        bar.AddChild(_delete);
        root.AddChild(bar);

        var main = new HBoxContainer();
        main.AddThemeConstantOverride("separation", 24);
        root.AddChild(main);

        // the wheel
        var left = new VBoxContainer();
        left.AddChild(_stage = BuildWheel());
        _hint = SettingsTab.Label(t, Text.Get("EW_PICK_SLOT"), 0.9f);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.VerticalAlignment = VerticalAlignment.Center;
        // a fixed box, two lines tall, whatever it says: were it to grow with a long name, the list beside it would narrow
        // and reflow under the mouse, pointing at another emote, whose name would resize it again, on and on
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _hint.MaxLinesVisible = 2;
        _hint.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _hint.ClipText = true;
        int hintSize = Mathf.RoundToInt(t.FontSize * 0.9f);
        _hint.CustomMinimumSize = new Vector2(WheelSize, Mathf.Ceil(t.Font.GetHeight(hintSize) * 2f + 4f));
        _hint.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _hint.AddThemeColorOverride("font_color", new Color(0.85f, 0.85f, 0.85f, 0.9f));
        left.AddChild(_hint);

        // emote binds, under the wheel
        left.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 18f), MouseFilter = Control.MouseFilterEnum.Ignore });
        Label bindsHead = SettingsTab.Label(t, Text.Get("EW_BINDS"), 1.05f);
        bindsHead.HorizontalAlignment = HorizontalAlignment.Center;
        bindsHead.AddThemeColorOverride("font_color", Gold);
        left.AddChild(bindsHead);
        Label bindsNote = Ui.Text(t, Text.Get("EW_BINDS_DESCRIPTION"), 0.8f, Ui.Dim, wrap: true);
        bindsNote.HorizontalAlignment = HorizontalAlignment.Center;
        bindsNote.CustomMinimumSize = new Vector2(WheelSize, 0f);
        left.AddChild(bindsNote);
        left.AddChild(new Control { CustomMinimumSize = new Vector2(0f, 8f), MouseFilter = Control.MouseFilterEnum.Ignore });
        _bindFlow = new HFlowContainer { CustomMinimumSize = new Vector2(WheelSize, 0f) };
        _bindFlow.AddThemeConstantOverride("h_separation", 18);
        _bindFlow.AddThemeConstantOverride("v_separation", 14);
        left.AddChild(_bindFlow);
        foreach (EmoteSettings.Bind bind in EmoteSettings.Binds)
        {
            var tile = new BindTile(this, bind.Key, bind.Emote);
            _tiles.Add(tile);
            _bindFlow.AddChild(tile.Root);
        }
        _addBind = AddTile();
        _bindFlow.AddChild(_addBind);
        _addBind.Visible = _tiles.Count < Wheel.EmoteBinds.Most;
        main.AddChild(left);

        // the emotes; the mouse wheel over them scrolls them, never the settings page behind
        var scroll = _scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0f, ListHeight),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        scroll.GuiInput += ListInput;
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(list);
        main.AddChild(scroll);
        foreach (EmotePack pack in EmoteRegistry.Packs)
        {
            Label head = SettingsTab.Label(t, pack.Name, 1f);
            head.AddThemeColorOverride("font_color", Gold);
            list.AddChild(head);
            // a big pack (Emote+ has about a thousand) opens a group at a time, its emotes made when it first opens
            bool big = pack.Emotes.Count > OpenUpTo;
            foreach (IGrouping<string, Emote> group in pack.Emotes.GroupBy(e => e.Group ?? ""))
            {
                List<Emote> emotes = group.ToList();
                if (!big)
                {
                    if (group.Key != "")
                    {
                        list.AddChild(SettingsTab.Label(t, group.Key, 0.85f));
                    }
                    list.AddChild(Flow(emotes));
                    continue;
                }
                list.AddChild(Fold(list, group.Key == "" ? Text.Get("EW_SHOW_ALL") : group.Key, emotes));
            }
        }

        Refresh();
    }

    private Control Flow(IEnumerable<Emote> emotes)
    {
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 6);
        flow.AddThemeConstantOverride("v_separation", 6);
        foreach (Emote emote in emotes)
        {
            flow.AddChild(Cell(emote));
        }
        return flow;
    }

    /// <summary>A group of a big pack, shut: its name and count, opening (and the first time, making) its emotes.</summary>
    private Control Fold(VBoxContainer list, string name, List<Emote> emotes)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        var toggle = new Button
        {
            Flat = true,
            Alignment = HorizontalAlignment.Left,
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            MouseForcePassScrollEvents = true,
        };
        toggle.AddThemeFontOverride("font", _t.Font);
        toggle.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(_t.FontSize * 0.85f));
        toggle.AddThemeColorOverride("font_color", Ui.Cream);
        toggle.AddThemeColorOverride("font_hover_color", Gold);
        toggle.AddThemeColorOverride("font_pressed_color", Gold);
        toggle.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        Control? flow = null;
        void Label() => toggle.Text = $"{(flow is { Visible: true } ? "▾" : "▸")}  {name}  ({emotes.Count})";
        toggle.Pressed += () =>
        {
            if (flow == null)
            {
                flow = Flow(emotes);
                box.AddChild(flow);
            }
            else
            {
                flow.Visible = !flow.Visible;
            }
            Label();
        };
        Label();
        box.AddChild(toggle);
        return box;
    }

    private string[]? Current => _current < _wheels.Count ? _wheels[_current] : null;

    private void Refresh()
    {
        _current = Math.Clamp(_current, 0, Math.Max(0, _wheels.Count - 1));
        _title.Text = _wheels.Count == 0 ? Text.Get("EW_NO_WHEELS") : Text.Get("EW_WHEEL_N", _current + 1, _wheels.Count);
        _prev.Disabled = _next.Disabled = _wheels.Count < 2;
        _delete.Disabled = _wheels.Count == 0;
        foreach (Slot slot in _slots)
        {
            slot.Show(EmoteRegistry.Find(Current?[slot.Index]));
        }
    }

    private void Save() => EmoteSettings.Wheels = _wheels;

    private void Turn(int step)
    {
        if (_wheels.Count > 1)
        {
            _current = (int)Mathf.PosMod(_current + step, _wheels.Count);
            Refresh();
        }
    }

    private void NewWheel()
    {
        _wheels.Add(Enumerable.Repeat("", EmoteSettings.Slots).ToArray());
        _current = _wheels.Count - 1;
        _selected = 0;
        Save();
        Refresh();
    }

    private void DeleteWheel()
    {
        if (Current == null)
        {
            return;
        }
        _wheels.RemoveAt(_current);
        Save();
        Refresh();
    }

    private void Select(int index)
    {
        if (_picked != null)
        {
            _picked = null;
            PaintBinds();
            Hint(null);
        }
        _selected = index;
        PaintAll();
        PointMarker();
    }

    private void PaintAll()
    {
        foreach (Slot slot in _slots)
        {
            slot.Paint();
        }
    }

    /// <summary>Put <paramref name="emote"/> in the picked slot (null empties it), then pick the next one.</summary>
    private void Put(Emote? emote) => Put(_selected, emote);

    private void Put(int index, Emote? emote)
    {
        if (Current == null)
        {
            if (emote == null)
            {
                return;
            }
            NewWheel();
        }
        Current![index] = emote?.Key ?? "";
        Save();
        _slots[index].Show(emote);
        Select(emote != null ? (index + 1) % EmoteSettings.Slots : index);
    }

    /// <summary>Two slots trade places (an empty one too).</summary>
    private void Swap(int a, int b)
    {
        if (Current is not { } wheel || a == b)
        {
            return;
        }
        (wheel[a], wheel[b]) = (wheel[b], wheel[a]);
        Save();
        _slots[a].Show(EmoteRegistry.Find(wheel[a]));
        _slots[b].Show(EmoteRegistry.Find(wheel[b]));
        Select(b);
    }

    private void Hint(Emote? emote)
    {
        if (_press?.Ghost == null)
        {
            _hint.Text = emote != null ? $"{emote.Name}  ·  {emote.Pack.Name}"
                : Text.Get(_listening != null ? "EW_BIND_LISTENING" : _picked != null ? "EW_PICK_FOR_BIND" : "EW_PICK_SLOT");
        }
    }

    // ---------------------------------------------------------------- scrolling the list

    /// <summary>
    /// The mouse wheel (or a touchpad) over the list scrolls it and is kept from the settings page, which would scroll too.
    /// Wheel events reach the list from every emote in it, as Godot passes them up past the tiles.
    /// </summary>
    private void ListInput(InputEvent e)
    {
        float by = e switch
        {
            InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } b => -ScrollStep * Notches(b),
            InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } b => ScrollStep * Notches(b),
            InputEventPanGesture pan => pan.Delta.Y * ScrollStep * 0.5f,
            _ => 0f,
        };
        bool wheel = e is InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown or MouseButton.WheelLeft or MouseButton.WheelRight } or InputEventPanGesture;
        // a press on the list's empty space would drag the settings page
        bool press = e is InputEventMouseButton { ButtonIndex: MouseButton.Left };
        if (by != 0f)
        {
            ScrollBy(by);
        }
        if (wheel || press)
        {
            _scroll.AcceptEvent();
        }
    }

    private static float Notches(InputEventMouseButton b) => b.Factor > 0f ? Math.Min(b.Factor, 4f) : 1f;

    private void ScrollBy(float by)
    {
        float max = Math.Max(0f, (float)_scroll.GetVScrollBar().MaxValue - _scroll.Size.Y);
        if (_scrollTween == null || !_scrollTween.IsRunning())
        {
            _scrollTo = _scroll.ScrollVertical;
        }
        _scrollTo = Math.Clamp(_scrollTo + by, 0f, max);
        _scrollTween?.Kill();
        _scrollTween = _scroll.CreateTween();
        _scrollTween.TweenProperty(_scroll, "scroll_vertical", (int)_scrollTo, 0.14).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
    }

    // ---------------------------------------------------------------- dragging

    /// <summary>
    /// The left button on an emote (<paramref name="from"/> -1) or a slot. A press that moves becomes a drag: a copy of the
    /// emote follows the mouse, and letting go over a slot puts it there (from the list) or swaps the two (from a slot).
    /// A press that doesn't move is a click. Godot keeps sending the pressed tile the mouse's moves until it's let go.
    /// </summary>
    private bool DragInput(InputEvent e, Control from, Emote? emote, int slot, Action click)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                EndDrag();
                _press = new Press { Emote = emote, From = slot, At = from.GetGlobalMousePosition() };
                return true;
            case InputEventMouseMotion when _press != null && Input.IsMouseButtonPressed(MouseButton.Left):
                Vector2 at = from.GetGlobalMousePosition();
                if (_press.Ghost == null && _press.Emote != null && at.DistanceTo(_press.At) > DragAfter)
                {
                    StartGhost(_press);
                }
                if (_press.Ghost != null)
                {
                    _press.Ghost.Root.GlobalPosition = at;
                    int slotAt = SlotAt(at);
                    Target(slotAt);
                    bool add = false;
                    BindTile? bind = slotAt < 0 ? BindAt(at, out add) : null;
                    Over(bind, add);
                }
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } when _press != null:
                Press p = _press;
                Vector2 end = from.GetGlobalMousePosition();
                int to = p.Ghost != null ? SlotAt(end) : -1;
                bool toAdd = false;
                BindTile? toBind = p.Ghost != null && to < 0 ? BindAt(end, out toAdd) : null;
                bool dragged = p.Ghost != null;
                EndDrag();
                if (!dragged)
                {
                    click();
                }
                else if (to >= 0 && p.From >= 0)
                {
                    Swap(p.From, to);
                }
                else if (to >= 0)
                {
                    Put(to, p.Emote);
                }
                else if (toBind != null)
                {
                    SetBind(toBind, p.Emote);   // from a slot too: the wheel keeps its emote
                }
                else if (toAdd)
                {
                    AddBind(p.Emote);
                }
                return true;
        }
        return false;
    }

    private void StartGhost(Press p)
    {
        EmoteView ghost = p.Ghost = p.Emote!.Visual.Create(Dragged);
        ghost.Playing = true;
        ghost.Root.TopLevel = true;   // follows the mouse, not the list's scroll
        ghost.Root.ZIndex = 100;
        ghost.Root.ZAsRelative = false;
        ghost.Root.Modulate = new Color(1f, 1f, 1f, 0.9f);
        Root.AddChild(ghost.Root);
        _hint.Text = Text.Get(p.From >= 0 ? "EW_DROP_SWAP" : "EW_DROP_SLOT");
    }

    private void EndDrag()
    {
        if (_press?.Ghost is { } ghost && GodotObject.IsInstanceValid(ghost.Root))
        {
            ghost.Root.QueueFree();
        }
        bool dragging = _press?.Ghost != null;
        _press = null;
        Target(-1);
        Over(null, false);
        if (dragging)
        {
            Hint(null);
        }
    }

    private void Target(int index)
    {
        if (_target == index)
        {
            return;
        }
        _target = index;
        PaintAll();
    }

    /// <summary>
    /// The slot under <paramref name="at"/> (a global position), or -1: picked by direction, as the game picks a slice
    /// from where its marker points, within the ring the slices make.
    /// </summary>
    private int SlotAt(Vector2 at)
    {
        Vector2 d = _stage.GetGlobalTransform().AffineInverse() * at - _middle;
        float r = d.Length();
        if (r < _hole || r > _reach)
        {
            return -1;
        }
        float turned = Mathf.Wrap(Mathf.Atan2(d.Y, d.X) + Mathf.Pi / 8f, 0f, Mathf.Tau);
        return Math.Clamp((int)(turned / (Mathf.Pi / 4f)), 0, _slots.Length - 1);
    }

    private void Hover(int index)
    {
        if (_hover == index)
        {
            return;
        }
        if (_hover >= 0)
        {
            _slots[_hover].Play(false);
        }
        _hover = index;
        if (index >= 0)
        {
            _slots[index].Play(true);
        }
        Hint(index >= 0 ? _slots[index].Emote : null);
        PaintAll();
    }

    /// <summary>
    /// The wheel takes the mouse as one piece (the game's slices are rotated squares that overlap): a press picks the slot
    /// under it and may start a drag; a right-click empties it.
    /// </summary>
    private void WheelInput(InputEvent e)
    {
        int at = SlotAt(_stage.GetGlobalMousePosition());
        if (e is InputEventMouseMotion && _press?.Ghost == null)
        {
            Hover(at);
        }
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            _stage.AcceptEvent();   // a press here never drags the settings page
            if (at < 0)
            {
                return;
            }
            Select(at);
        }
        if (DragInput(e, _stage, at >= 0 ? _slots[at].Emote : null, at, () => { }))
        {
            _stage.AcceptEvent();
        }
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && at >= 0)
        {
            EndDrag();
            Put(at, null);
            _stage.AcceptEvent();
        }
    }

    // ---------------------------------------------------------------- the wheel itself

    /// <summary>
    /// The game's own wheel, copied: its eight slices (their art, places and tints), the emotes on them placed as the wheel
    /// places them, and the character's marker in the middle; all shrunk to fit. Should the game's wheel not be found, plain
    /// drawn slices stand in.
    /// </summary>
    private Control BuildWheel()
    {
        var stage = new Control
        {
            CustomMinimumSize = new Vector2(WheelSize, WheelSize),
            MouseFilter = Control.MouseFilterEnum.Pass,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        var ring = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        stage.AddChild(ring);

        Vector2 middle;
        NReactionWheel? game = GameWheel();
        if (game != null)
        {
            middle = game.Size * 0.5f;
            for (int i = 0; i < _slots.Length; i++)
            {
                var src = game.GetNode<NReactionWheelWedge>(Wheel.WheelPatches.Wedges[i]);
                Vector2 home = Home(src);
                var copy = new TextureRect
                {
                    Texture = src.Texture,
                    ExpandMode = src.ExpandMode,
                    StretchMode = src.StretchMode,
                    FlipH = src.FlipH,
                    FlipV = src.FlipV,
                    Material = src.Material,
                    CustomMinimumSize = src.CustomMinimumSize,
                    Size = src.Size,
                    PivotOffset = src.PivotOffset,
                    Rotation = src.Rotation,
                    Scale = src.Scale,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                _slots[i] = new Slot(this, i, copy, home == Vector2.Zero ? src.Position : home, OnWheel);
            }
            if (game.GetNodeOrNull<TextureRect>("Marker") is { Texture: not null } marker)
            {
                _marker = new TextureRect
                {
                    Texture = marker.Texture,
                    ExpandMode = marker.ExpandMode,
                    StretchMode = marker.StretchMode,
                    Size = marker.Size,
                    PivotOffset = marker.Size * 0.5f,   // turns about its middle, staying in the middle
                    Scale = marker.Scale,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                _markerHome = (game.Size - marker.Size) * 0.5f;
            }
        }
        else
        {
            middle = Vector2.One * Drawn.Middle;
            for (int i = 0; i < _slots.Length; i++)
            {
                Control slice = Drawn.Slice(i, out Vector2 home);
                _slots[i] = new Slot(this, i, slice, home, Drawn.OnSlice);
            }
        }

        foreach (Slot slot in _slots)
        {
            ring.AddChild(slot.Wedge);
        }
        if (_marker != null)
        {
            ring.AddChild(_marker);
        }

        // fit the ring, a slice moved out included, in the stage
        float extent = _slots.SelectMany(s => Corners(s.Wedge, s.Home)).Max(p => p.DistanceTo(middle)) + Push;
        float scale = WheelSize * 0.5f / extent;
        ring.Scale = Vector2.One * scale;
        ring.Position = Vector2.One * WheelSize * 0.5f - middle * scale;
        _middle = Vector2.One * WheelSize * 0.5f;
        _reach = WheelSize * 0.5f;
        _hole = _slots.Min(s => (s.Home + s.EmoteAt - middle).Length()) * scale * 0.45f;

        stage.GuiInput += WheelInput;
        stage.MouseExited += () =>
        {
            if (_press?.Ghost == null)
            {
                Hover(-1);
            }
        };
        PaintAll();
        PointMarker();
        return stage;
    }

    private static NReactionWheel? GameWheel()
    {
        try
        {
            NReactionWheel? wheel = NGame.Instance?.ReactionWheel;
            return wheel != null && GodotObject.IsInstanceValid(wheel) && Wheel.WheelPatches.Wedges.All(w => wheel.GetNodeOrNull<NReactionWheelWedge>(w) is { Texture: not null })
                ? wheel
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>A control's four corners in its parent, had it sat at <paramref name="at"/>.</summary>
    private static IEnumerable<Vector2> Corners(Control c, Vector2 at)
    {
        Transform2D xf = new Transform2D(c.Rotation, c.Scale, 0f, at + c.PivotOffset) * new Transform2D(0f, -c.PivotOffset);
        Vector2 s = c.Size;
        return new[] { xf * Vector2.Zero, xf * new Vector2(s.X, 0f), xf * new Vector2(0f, s.Y), xf * s };
    }

    /// <summary>The game's marker, in the middle, turned toward the picked slot.</summary>
    private void PointMarker()
    {
        if (_marker != null)
        {
            _marker.Position = _markerHome;
            _marker.Rotation = Mathf.DegToRad(45f * _selected) - Mathf.Pi / 2f;
        }
    }

    /// <summary>Stand-in slices, drawn, for when the game's wheel can't be found.</summary>
    private static class Drawn
    {
        public const float Middle = 200f, OnSlice = 100f;
        private const float Inner = 70f, Outer = 190f, Centre = 130f;
        private static readonly Vector2 Size = new(Outer - Inner + 4f, 2f * Outer * 0.3827f + 4f);   // sin 22.5°

        public static Control Slice(int index, out Vector2 home)
        {
            float angle = Mathf.DegToRad(45f * index);
            var slice = new Control { Size = Size, PivotOffset = Size * 0.5f, Rotation = angle, MouseFilter = Control.MouseFilterEnum.Ignore };
            home = Vector2.One * Middle + Vector2.Right.Rotated(angle) * Centre - Size * 0.5f;
            Vector2 o = Size * 0.5f - new Vector2(Centre, 0f);   // the wheel's middle, in the slice
            slice.Draw += () =>
            {
                var points = new List<Vector2>();
                const int steps = 12;
                float half = Mathf.DegToRad(21f);
                for (int s = 0; s <= steps; s++)
                {
                    points.Add(o + Vector2.Right.Rotated(-half + 2f * half * s / steps) * Outer);
                }
                for (int s = steps; s >= 0; s--)
                {
                    points.Add(o + Vector2.Right.Rotated(-half + 2f * half * s / steps) * Inner);
                }
                slice.DrawColoredPolygon(points.ToArray(), Colors.White);
            };
            return slice;
        }
    }

    /// <summary>An emote to pick: a tile that plays it while hovered.</summary>
    private Control Cell(Emote emote)
    {
        var cell = new Control
        {
            CustomMinimumSize = new Vector2(CellSize, CellSize),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = true,   // the list above scrolls
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        EmoteView view = emote.Visual.Create(OnCell);
        view.Root.Position = Vector2.One * CellSize * 0.5f;
        cell.AddChild(view.Root);
        bool hover = false;
        cell.Draw += () =>
        {
            var rect = new Rect2(Vector2.Zero, cell.Size);
            cell.DrawStyleBox(Box(hover ? Ink with { A = 0.95f } : Ink, hover ? Gold : Faint, 8), rect);
        };
        cell.MouseEntered += () =>
        {
            hover = true;
            view.Time = 0f;
            view.Playing = true;
            Hint(emote);
            cell.QueueRedraw();
        };
        cell.MouseExited += () =>
        {
            hover = false;
            view.Playing = false;
            Hint(null);
            cell.QueueRedraw();
        };
        cell.GuiInput += e =>
        {
            if (DragInput(e, cell, emote, -1, () => Choose(emote)))
            {
                cell.AcceptEvent();
            }
        };
        return cell;
    }

    /// <summary>
    /// One of the wheel's eight slots: a slice, with its emote placed and turned upright as on the game's wheel. The picked
    /// slot (and one a drag is over) shows as the game shows the slice pointed at: lit and moved out; a hovered one is lit
    /// a little.
    /// </summary>
    private sealed class Slot
    {
        private readonly WheelEditor _editor;
        private readonly Control _mark;
        private readonly float _size;
        private EmoteView? _view;
        private Tween? _tween;
        private bool? _lit;
        private bool _hovered;

        public Slot(WheelEditor editor, int index, Control wedge, Vector2 home, float size)
        {
            _editor = editor;
            Index = index;
            Wedge = wedge;
            Home = home;
            _size = size;
            wedge.Position = home;
            wedge.SelfModulate = Rest;
            EmoteAt = wedge.Size * 0.5f + new Vector2(Outward, 0f);

            // an empty slot: a small plus where its emote would be
            _mark = new Control { Position = EmoteAt, Rotation = -wedge.Rotation, MouseFilter = Control.MouseFilterEnum.Ignore };
            _mark.Draw += () =>
            {
                Color plus = new(1f, 1f, 1f, 0.35f);
                float arm = _size * 0.1f, width = Math.Max(3f, _size * 0.03f);
                _mark.DrawLine(new Vector2(-arm, 0f), new Vector2(arm, 0f), plus, width, antialiased: true);
                _mark.DrawLine(new Vector2(0f, -arm), new Vector2(0f, arm), plus, width, antialiased: true);
            };
            wedge.AddChild(_mark);
        }

        public int Index { get; }

        public Control Wedge { get; }

        /// <summary>Where the slice rests, in the wheel.</summary>
        public Vector2 Home { get; }

        /// <summary>Where its emote sits, in the slice.</summary>
        public Vector2 EmoteAt { get; }

        public Emote? Emote { get; private set; }

        public void Show(Emote? emote)
        {
            if (_view != null && GodotObject.IsInstanceValid(_view.Root))
            {
                _view.Root.QueueFree();
            }
            _view = null;
            Emote = emote;
            _mark.Visible = emote == null;
            if (emote != null)
            {
                _view = emote.Visual.Create(_size);
                _view.Root.Position = EmoteAt;
                _view.Root.Rotation = -Wedge.Rotation;   // upright
                _view.Playing = _editor._hover == Index;
                Wedge.AddChild(_view.Root);
            }
        }

        /// <summary>Hovered, its emote plays from the start; otherwise it rests.</summary>
        public void Play(bool on)
        {
            if (_view != null)
            {
                if (on)
                {
                    _view.Time = 0f;
                }
                _view.Playing = on;
            }
        }

        public void Paint()
        {
            bool lit = (_editor._picked == null && _editor._selected == Index) || _editor._target == Index, hovered = _editor._hover == Index;
            if (_lit == lit && _hovered == hovered)
            {
                return;
            }
            bool first = _lit == null;
            _lit = lit;
            _hovered = hovered;
            Color tint = lit ? Lit : hovered ? Hovered : Rest;
            Vector2 at = Home + (lit ? Vector2.Right.Rotated(Wedge.Rotation) * Push : Vector2.Zero);
            _tween?.Kill();
            if (first || !Wedge.IsInsideTree())
            {
                Wedge.SelfModulate = tint;
                Wedge.Position = at;
                return;
            }
            // the game's own timings: quick out, slower back
            double time = lit ? 0.05 : 0.2;
            _tween = Wedge.CreateTween().SetParallel();
            _tween.TweenProperty(Wedge, "position", at, time).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            _tween.TweenProperty(Wedge, "self_modulate", tint, time).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        }
    }

    // ---------------------------------------------------------------- emote binds

    /// <summary>An emote clicked in the list: into the picked bind, if one is, else the wheel's picked slot.</summary>
    private void Choose(Emote emote)
    {
        if (_picked is { } bind)
        {
            SetBind(bind, emote);
        }
        else
        {
            Put(emote);
        }
    }

    private void SaveBinds() => EmoteSettings.Binds = _tiles.Select(b => new EmoteSettings.Bind(b.Key, b.EmoteKey)).ToList();

    private void PaintBinds()
    {
        foreach (BindTile tile in _tiles)
        {
            tile.Socket.QueueRedraw();
        }
        _addBind.QueueRedraw();
    }

    /// <summary>A click on a bind's socket picks it to take the next emote clicked; another click lets it go.</summary>
    private void PickBind(BindTile tile)
    {
        _picked = _picked == tile ? null : tile;
        PaintBinds();
        PaintAll();
        Hint(null);
    }

    /// <summary>Put <paramref name="emote"/> on a bind (null empties it). One with no key yet then asks for its key.</summary>
    private void SetBind(BindTile tile, Emote? emote)
    {
        tile.EmoteKey = emote?.Key ?? "";
        tile.Show();
        SaveBinds();
        if (emote != null && _picked != null)
        {
            _picked = null;
            PaintAll();
        }
        PaintBinds();
        Hint(null);
        if (emote != null && tile.Key == "")
        {
            Listen(tile);
        }
    }

    /// <summary>A new bind, holding <paramref name="emote"/> (then asking for its key), or empty and picked to take one.</summary>
    private void AddBind(Emote? emote)
    {
        if (_tiles.Count >= Wheel.EmoteBinds.Most)
        {
            return;
        }
        var tile = new BindTile(this, "", emote?.Key ?? "");
        _tiles.Add(tile);
        _bindFlow.AddChild(tile.Root);
        _bindFlow.MoveChild(tile.Root, _tiles.Count - 1);   // before the add tile
        _addBind.Visible = _tiles.Count < Wheel.EmoteBinds.Most;
        SaveBinds();
        if (emote == null)
        {
            _picked = null;
            PickBind(tile);
        }
        else
        {
            Listen(tile);
        }
    }

    private void RemoveBind(BindTile tile)
    {
        if (_listening == tile)
        {
            StopListening();
        }
        if (_picked == tile)
        {
            _picked = null;
            PaintAll();
        }
        _tiles.Remove(tile);
        tile.Root.QueueFree();
        _addBind.Visible = true;
        SaveBinds();
        Hint(null);
    }

    /// <summary>The bind's key box waits for a key (or a mouse button over it); a click on it while it waits stops it.</summary>
    private void Listen(BindTile tile)
    {
        bool again = _listening == tile;
        StopListening();
        if (again)
        {
            return;
        }
        _listening = tile;
        Wheel.EmoteBinds.Listening = true;
        tile.KeyButton.GrabFocus();
        tile.Show();
        Hint(null);
    }

    private void StopListening()
    {
        if (_listening is not { } tile)
        {
            return;
        }
        _listening = null;
        Wheel.EmoteBinds.Listening = false;
        if (GodotObject.IsInstanceValid(tile.KeyButton) && tile.KeyButton.HasFocus())
        {
            tile.KeyButton.ReleaseFocus();
        }
        tile.Show();
        Hint(null);
    }

    /// <summary>
    /// While a bind waits, the next key or mouse button is its key: with Shift, Ctrl or Alt if they're held, so a bind can
    /// keep clear of the game's own keys. The wheel's key can't be taken; one another bind has moves here. Esc cancels.
    /// </summary>
    private void BindKeyInput(BindTile tile, InputEvent e)
    {
        if (_listening != tile || e is InputEventMouseMotion || e is InputEventMouseButton { ButtonIndex: MouseButton.Left })
        {
            return;   // the box's own click decides
        }
        tile.KeyButton.AcceptEvent();
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape })
        {
            StopListening();
            return;
        }
        if (Wheel.EmoteBinds.Binding(e) is not { } binding)
        {
            return;   // a modifier alone, or a release: still waiting
        }
        if (Wheel.EmoteBinds.OpensWheel(e))
        {
            _hint.Text = Text.Get("EW_BIND_WHEEL_KEY");
            return;
        }
        foreach (BindTile other in _tiles.Where(b => b != tile && b.Key == binding))
        {
            other.Key = "";
            other.Show();
        }
        tile.Key = binding;
        SaveBinds();
        StopListening();
    }

    /// <summary>The bind (or the add tile) under <paramref name="at"/>, a global position.</summary>
    private BindTile? BindAt(Vector2 at, out bool add)
    {
        add = _addBind.Visible && Inside(_addBind, at);
        return add ? null : _tiles.FirstOrDefault(b => Inside(b.Socket, at));
    }

    private static bool Inside(Control c, Vector2 at) =>
        c.IsVisibleInTree() && new Rect2(Vector2.Zero, c.Size).HasPoint(c.GetGlobalTransform().AffineInverse() * at);

    private void Over(BindTile? bind, bool add)
    {
        if (_over == bind && _overAdd == add)
        {
            return;
        }
        _over = bind;
        _overAdd = add;
        PaintBinds();
    }

    /// <summary>The tile that adds a bind: click it, or drop an emote on it.</summary>
    private Control AddTile()
    {
        var tile = new Control
        {
            CustomMinimumSize = new Vector2(BindWidth, BindHeight),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = "",
        };
        bool hover = false;
        Label label = SettingsTab.Label(_t, Text.Get("EW_ADD_BIND"), 0.78f);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Bottom;
        label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        label.OffsetBottom = -10f;
        label.AddThemeColorOverride("font_color", Ui.Dim);
        tile.AddChild(label);
        tile.Draw += () =>
        {
            bool lit = hover || _overAdd;
            tile.DrawStyleBox(Box(Colors.Transparent, lit ? Gold : Faint, 10), new Rect2(Vector2.Zero, tile.Size));
            Vector2 mid = new(tile.Size.X * 0.5f, tile.Size.Y * 0.4f);
            Color plus = lit ? Gold : new Color(1f, 1f, 1f, 0.45f);
            tile.DrawLine(mid - new Vector2(12f, 0f), mid + new Vector2(12f, 0f), plus, 3f, antialiased: true);
            tile.DrawLine(mid - new Vector2(0f, 12f), mid + new Vector2(0f, 12f), plus, 3f, antialiased: true);
        };
        tile.MouseEntered += () =>
        {
            hover = true;
            tile.QueueRedraw();
        };
        tile.MouseExited += () =>
        {
            hover = false;
            tile.QueueRedraw();
        };
        tile.GuiInput += e =>
        {
            if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                tile.AcceptEvent();
                AddBind(null);
            }
        };
        return tile;
    }

    /// <summary>
    /// One emote bind: its emote in a socket (click to pick it, drag onto it, drag it out to copy it, right-click to empty
    /// it, the cross to remove the bind) and its key under it.
    /// </summary>
    private sealed class BindTile
    {
        private readonly WheelEditor _editor;
        private EmoteView? _view;
        private bool _hover;

        public string Key;
        public string EmoteKey;

        public VBoxContainer Root { get; }

        public Control Socket { get; }

        public Button KeyButton { get; }

        public Emote? Emote => EmoteRegistry.Find(EmoteKey);

        public BindTile(WheelEditor editor, string key, string emote)
        {
            _editor = editor;
            Key = key;
            EmoteKey = emote;
            Root = new VBoxContainer { CustomMinimumSize = new Vector2(BindWidth, 0f) };
            Root.AddThemeConstantOverride("separation", 6);

            Socket = new Control
            {
                CustomMinimumSize = new Vector2(BindWidth, BindHeight),
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            };
            Socket.Draw += () =>
            {
                bool lit = editor._picked == this || editor._over == this;
                Color border = lit ? Gold : _hover ? Gold with { A = 0.6f } : Faint;
                Socket.DrawStyleBox(Box(_hover || lit ? Ink with { A = 0.95f } : Ink, border, 10, lit ? 3 : 2), new Rect2(Vector2.Zero, Socket.Size));
                if (_view == null)
                {
                    Vector2 mid = Socket.Size * 0.5f;
                    Color plus = new(1f, 1f, 1f, 0.35f);
                    Socket.DrawLine(mid - new Vector2(10f, 0f), mid + new Vector2(10f, 0f), plus, 3f, antialiased: true);
                    Socket.DrawLine(mid - new Vector2(0f, 10f), mid + new Vector2(0f, 10f), plus, 3f, antialiased: true);
                }
            };
            Socket.MouseEntered += () =>
            {
                _hover = true;
                if (_view != null)
                {
                    _view.Time = 0f;
                    _view.Playing = true;
                }
                editor.Hint(Emote);
                Socket.QueueRedraw();
            };
            Socket.MouseExited += () =>
            {
                _hover = false;
                if (_view != null)
                {
                    _view.Playing = false;
                }
                editor.Hint(null);
                Socket.QueueRedraw();
            };
            Socket.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
                {
                    editor.EndDrag();
                    editor.SetBind(this, null);
                    Socket.AcceptEvent();
                }
                else if (editor.DragInput(e, Socket, Emote, -1, () => editor.PickBind(this)))
                {
                    Socket.AcceptEvent();
                }
            };
            Socket.AddChild(Cross());
            Root.AddChild(Socket);

            KeyButton = Ui.Button(editor._t, "", () => editor.Listen(this), 0.72f, new Vector2(BindWidth, BindKeyHeight));
            KeyButton.FocusMode = Control.FocusModeEnum.All;   // keys reach the box while it waits
            KeyButton.ClipText = true;
            KeyButton.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            KeyButton.GuiInput += e => editor.BindKeyInput(this, e);
            KeyButton.FocusExited += () =>
            {
                if (editor._listening == this)
                {
                    editor.StopListening();
                }
            };
            Root.AddChild(KeyButton);
            Show();
        }

        /// <summary>The cross in the socket's corner that removes the bind; drawn, so it needs no glyph from the font.</summary>
        private Control Cross()
        {
            const float size = 26f;
            var cross = new Control
            {
                Position = new Vector2(BindWidth - size - 4f, 4f),
                Size = new Vector2(size, size),
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            };
            bool hover = false;
            cross.Draw += () =>
            {
                Color ink = hover ? Gold : new Color(1f, 1f, 1f, 0.4f);
                const float arm = 6f;
                Vector2 mid = cross.Size * 0.5f;
                cross.DrawLine(mid + new Vector2(-arm, -arm), mid + new Vector2(arm, arm), ink, 2.5f, antialiased: true);
                cross.DrawLine(mid + new Vector2(-arm, arm), mid + new Vector2(arm, -arm), ink, 2.5f, antialiased: true);
            };
            cross.MouseEntered += () =>
            {
                hover = true;
                cross.QueueRedraw();
            };
            cross.MouseExited += () =>
            {
                hover = false;
                cross.QueueRedraw();
            };
            cross.GuiInput += e =>
            {
                if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                {
                    cross.AcceptEvent();
                    _editor.RemoveBind(this);
                }
            };
            return cross;
        }

        public void Show()
        {
            if (_view != null && GodotObject.IsInstanceValid(_view.Root))
            {
                _view.Root.QueueFree();
            }
            _view = null;
            if (Emote is { } emote)
            {
                _view = emote.Visual.Create(OnBind);
                _view.Root.Position = new Vector2(BindWidth, BindHeight) * 0.5f;
                _view.Playing = _hover;
                Socket.AddChild(_view.Root);
                Socket.MoveChild(_view.Root, 0);   // under the cross
            }
            Socket.QueueRedraw();

            bool waiting = _editor._listening == this;
            KeyButton.Text = waiting ? Text.Get("EW_KEY_PRESS") : Key == "" ? Text.Get("EW_BIND_SET_KEY") : Wheel.EmoteBinds.Name(Key);
            if (waiting)
            {
                Ui.Chosen(KeyButton, Gold, Ui.Dark);
            }
            else
            {
                Ui.Plain(KeyButton);
            }
        }
    }

    private Button Button(string text, Action pressed) => Ui.Button(_t, text, pressed);

    private static StyleBoxFlat Box(Color fill, Color border, int corner, int width = 2) => Ui.Box(fill, border, corner, 0f, width);
}
