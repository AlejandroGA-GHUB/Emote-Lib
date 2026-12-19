using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Emotes;

/// <summary>
/// One emote on screen: a node sized to fit a square of the size it was made for, centred on its position. It animates
/// while <see cref="Playing"/> and rests on one picture otherwise (the wheel plays only the emote pointed at).
/// Views are driven from the scene tree's frame signal, and stop on their own once their node is freed.
/// </summary>
internal sealed class EmoteView
{
    public EmoteView(float size)
    {
        Size = size;
        Root = new Node2D { Name = "Emote" };
    }

    public Node2D Root { get; }

    public float Size { get; }

    public bool Playing { get; set; }

    /// <summary>Time spent playing, in seconds.</summary>
    public float Time { get; set; }

    /// <summary>Called every frame with the frame's length.</summary>
    public Action<float>? Tick { get; set; }

    private static readonly List<EmoteView> Live = new();
    private static bool _hooked;

    public static EmoteView Track(EmoteView view)
    {
        Live.Add(view);
        if (!_hooked && Engine.GetMainLoop() is SceneTree tree)
        {
            _hooked = true;
            tree.ProcessFrame += Frame;
        }
        return view;
    }

    private static void Frame()
    {
        if (Live.Count == 0 || Engine.GetMainLoop() is not SceneTree tree)
        {
            return;
        }
        float dt = (float)tree.Root.GetProcessDeltaTime();
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            EmoteView v = Live[i];
            if (!GodotObject.IsInstanceValid(v.Root))
            {
                Live.RemoveAt(i);
                continue;
            }
            if (!v.Root.IsInsideTree() || !v.Root.IsVisibleInTree())
            {
                continue;
            }
            if (v.Playing)
            {
                v.Time += dt;
            }
            try
            {
                v.Tick?.Invoke(dt);
            }
            catch (Exception e)
            {
                v.Tick = null;
                Log.Warn($"{ModEntry.LogTag} An emote stopped drawing ({e.Message}).");
            }
        }
    }
}

/// <summary>How an emote looks: makes views of it.</summary>
public abstract class EmoteVisual
{
    internal abstract EmoteView Create(float size);

    /// <summary>How long it stays over the table, in seconds.</summary>
    public virtual float Duration => 2.1f;

    /// <summary>The file it comes from, for the file search to skip.</summary>
    public virtual string? Path => null;

    /// <summary>Start loading, so it's ready by the time it's shown.</summary>
    public virtual void Warm()
    {
    }
}

/// <summary>A still picture.</summary>
internal sealed class TextureVisual : EmoteVisual
{
    private readonly string _path;

    public TextureVisual(string path) => _path = path;

    public override string? Path => _path;

    public override void Warm() => Assets.Texture(_path);

    internal override EmoteView Create(float size)
    {
        var view = new EmoteView(size);
        var sprite = new Sprite2D { TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        view.Root.AddChild(sprite);
        void Fit()
        {
            if (sprite.Texture == null && Assets.Texture(_path) is { } tex)
            {
                sprite.Texture = tex;
                Vector2 s = tex.GetSize();
                sprite.Scale = Vector2.One * (size / Math.Max(1f, Math.Max(s.X, s.Y)));
            }
        }
        Fit();
        if (sprite.Texture == null)
        {
            view.Tick = _ => Fit();
        }
        return EmoteView.Track(view);
    }
}

/// <summary>
/// One row of a sprite sheet: square cells, <c>frames</c> of them from column <c>column</c>, played at <c>fps</c> or for
/// each frame's own time (<c>durations</c>, in seconds, as Epic Seven's emotes hold their last frame); at rest it shows
/// frame <c>rest</c>.
/// </summary>
internal sealed class SheetVisual : EmoteVisual
{
    private readonly string _path;
    private readonly int _cell, _row, _column, _frames, _rest;
    private readonly float _fps;
    private readonly float[]? _ends;   // when each frame ends, from the start of a loop

    public SheetVisual(string path, int cell, int row, int column, int frames, float fps, int rest, float[]? durations = null)
    {
        _path = path;
        _cell = Math.Max(1, cell);
        _row = row;
        _column = column;
        _frames = Math.Max(1, frames);
        _fps = fps > 0 ? fps : 10f;
        _rest = Math.Clamp(rest, 0, _frames - 1);
        if (durations is { Length: > 0 } && durations.Length == _frames && durations.All(d => d > 0f))
        {
            _ends = new float[_frames];
            float t = 0f;
            for (int i = 0; i < _frames; i++)
            {
                _ends[i] = t += durations[i];
            }
        }
    }

    public override string? Path => _path;

    /// <summary>At least one full loop over the table.</summary>
    public override float Duration => Math.Max(2.1f, _ends?[^1] ?? 0f);

    public override void Warm() => Assets.Texture(_path);

    private Rect2 Frame(int i) => new((_column + i) * _cell, _row * _cell, _cell, _cell);

    private int FrameAt(float time)
    {
        if (_ends == null)
        {
            return Mathf.PosMod(Mathf.FloorToInt(time * _fps), _frames);
        }
        float t = Mathf.PosMod(time, _ends[^1]);
        int i = 0;
        while (i < _frames - 1 && t >= _ends[i])
        {
            i++;
        }
        return i;
    }

    internal override EmoteView Create(float size)
    {
        var view = new EmoteView(size);
        var sprite = new Sprite2D
        {
            RegionEnabled = true,
            RegionRect = Frame(_rest),
            Scale = Vector2.One * (size / _cell),
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        view.Root.AddChild(sprite);
        view.Tick = _ =>
        {
            if (sprite.Texture == null)
            {
                sprite.Texture = Assets.Texture(_path);
            }
            Rect2 frame = Frame(view.Playing ? FrameAt(view.Time) : _rest);
            if (sprite.RegionRect != frame)
            {
                sprite.RegionRect = frame;
            }
        };
        view.Tick(0f);
        return EmoteView.Track(view);
    }
}

/// <summary>
/// A Spine animation (a SkeletonDataResource .tres, as CZN's ping emoticons are): measured once it has drawn so it fits
/// its square, looped while playing, and held on a pose partway in at rest.
/// </summary>
internal sealed class SpineVisual : EmoteVisual
{
    private readonly string _path;
    private readonly string? _animation;
    private float? _duration;

    public SpineVisual(string path, string? animation)
    {
        _path = path;
        _animation = string.IsNullOrWhiteSpace(animation) ? null : animation;
    }

    public override string? Path => _path;

    public override float Duration => Math.Max(2.1f, _duration ?? 0f);

    internal override EmoteView Create(float size)
    {
        var view = new EmoteView(size);
        Node2D? sprite = null;
        MegaSprite? mega = null;
        MegaAnimationState? state = null;
        string? anim = null;
        bool manual = false, measured = false, wasPlaying = false, failed = false;
        int frames = 0;

        // Spine only poses a sprite that's visible in the tree (update_skeleton skips the rest), so while it's being posed
        // and measured it stays visible but fully transparent, never hidden.
        void Build()
        {
            if (!ResourceLoader.Exists(_path) || ResourceLoader.Load(_path) is not Resource data
                || ClassDB.Instantiate("SpineSprite").AsGodotObject() is not Node2D made)
            {
                failed = true;
                return;
            }
            sprite = made;
            sprite.Set("skeleton_data_res", data);
            sprite.Modulate = new Color(1f, 1f, 1f, 0f);   // Modulate reaches the slot meshes Spine draws as children
            view.Root.AddChild(sprite);
            mega = new MegaSprite(Variant.From<GodotObject>(sprite));
            anim = _animation != null && mega.HasAnimation(_animation) ? _animation : mega.HasAnimation("touch") ? "touch" : FirstAnimation(data);
            if (anim == null)
            {
                failed = true;
            }
        }

        // The animation state can take a frame to exist: keep asking until it does.
        bool Start()
        {
            state ??= mega!.TryGetAnimationState();
            if (state == null)
            {
                return false;
            }
            state.SetAnimation(anim!, loop: true);
            _duration ??= state.GetCurrentAnimationDuration();
            // driven by hand so it can stand still while not pointed at
            manual = sprite!.HasMethod("update_skeleton") && sprite.Get("update_mode").VariantType != Variant.Type.Nil;
            if (manual)
            {
                sprite.Set("update_mode", 2);
                sprite.Call("update_skeleton", RestTime);
            }
            return true;
        }

        view.Tick = dt =>
        {
            if (failed)
            {
                view.Tick = null;
                return;
            }
            if (sprite == null)
            {
                Build();
                return;
            }
            if (state == null)
            {
                Start();
                return;
            }
            if (manual && view.Playing)
            {
                if (!wasPlaying)
                {
                    state.SetAnimation(anim!, loop: true);
                }
                sprite.Call("update_skeleton", dt);
            }
            wasPlaying = view.Playing;
            if (!measured && ++frames >= 2)
            {
                if (manual && !view.Playing)
                {
                    sprite.Call("update_skeleton", 0f);   // pose again now that it's surely on screen
                }
                measured = true;
                Fit(sprite, size);
                sprite.Modulate = Colors.White;
            }
        };
        return EmoteView.Track(view);
    }

    /// <summary>The pose shown at rest: partway in, once the emote has popped in.</summary>
    private float RestTime => Math.Min(0.6f, (_duration ?? 1f) * 0.5f);

    private static string? FirstAnimation(Resource data)
    {
        try
        {
            var names = new MegaSkeletonDataResource(Variant.From<GodotObject>(data)).GetAnimationNames();
            return names.Count > 0 ? names[0] : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Scale and centre the skeleton's drawn bounds on the square.</summary>
    private static void Fit(Node2D sprite, float size)
    {
        Rect2 bounds = new(-100f, -100f, 200f, 200f);
        try
        {
            if (sprite.Call("get_skeleton").AsGodotObject() is { } skeleton && skeleton.HasMethod("get_bounds"))
            {
                Rect2 b = skeleton.Call("get_bounds").AsRect2();
                if (b.Size.X > 1f && b.Size.Y > 1f)
                {
                    bounds = b;
                }
            }
        }
        catch
        {
            // the default square
        }
        float scale = size / Math.Max(bounds.Size.X, bounds.Size.Y);
        sprite.Scale = Vector2.One * scale;
        sprite.Position = -bounds.GetCenter() * scale;
    }
}

/// <summary>A picture made by code (a mod passing a texture through the API).</summary>
internal sealed class CallbackVisual : EmoteVisual
{
    private readonly Func<Texture2D?> _texture;

    public CallbackVisual(Func<Texture2D?> texture) => _texture = texture;

    internal override EmoteView Create(float size)
    {
        var view = new EmoteView(size);
        var sprite = new Sprite2D { TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        view.Root.AddChild(sprite);
        view.Tick = _ =>
        {
            if (sprite.Texture != null)
            {
                return;
            }
            Texture2D? tex = null;
            try
            {
                tex = _texture();
            }
            catch
            {
                // try again next frame
            }
            if (tex != null)
            {
                sprite.Texture = tex;
                Vector2 s = tex.GetSize();
                sprite.Scale = Vector2.One * (size / Math.Max(1f, Math.Max(s.X, s.Y)));
            }
        };
        view.Tick(0f);
        return EmoteView.Track(view);
    }
}
