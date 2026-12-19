using EmoteWheel.Emotes;
using Godot;

namespace EmoteWheel.Settings;

/// <summary>What the player chose, kept in user://EmoteWheel/settings.cfg so it survives restarts. All client side.</summary>
internal static class EmoteSettings
{
    private const string Dir = "user://EmoteWheel";
    private const string FilePath = Dir + "/settings.cfg";

    public const int Slots = 8;

    private static ConfigFile? _cfg;

    private static ConfigFile Cfg
    {
        get
        {
            if (_cfg == null)
            {
                _cfg = new ConfigFile();
                _cfg.Load(FilePath); // a missing file just leaves the defaults
            }
            return _cfg;
        }
    }

    /// <summary>A pack's state: on the wheel, off it (friends' still show), or muted (friends' hidden as well).</summary>
    public enum PackMode
    {
        On,
        Off,
        Muted,
    }

    public static PackMode Mode(EmotePack pack)
    {
        string[] on = List("packs", "on"), off = List("packs", "off"), muted = List("packs", "muted");
        if (muted.Contains(pack.Id))
        {
            return PackMode.Muted;
        }
        if (off.Contains(pack.Id))
        {
            return PackMode.Off;
        }
        return pack.OffByDefault && !on.Contains(pack.Id) ? PackMode.Off : PackMode.On;
    }

    public static void SetMode(EmotePack pack, PackMode mode)
    {
        Put("packs", "on", With(List("packs", "on"), pack.Id, mode == PackMode.On && pack.OffByDefault));
        Put("packs", "off", With(List("packs", "off"), pack.Id, mode == PackMode.Off && !pack.OffByDefault));
        Put("packs", "muted", With(List("packs", "muted"), pack.Id, mode == PackMode.Muted));
        Save();
    }

    public static bool OnWheel(EmotePack pack) => Mode(pack) == PackMode.On;

    /// <summary>Whether a friend's emote from this pack shows.</summary>
    public static bool Shown(EmotePack pack) => Mode(pack) != PackMode.Muted;

    /// <summary>Every pack that's on gets its own pages after your own wheels (default on).</summary>
    public static bool PackPages
    {
        get => Cfg.GetValue("wheel", "pack_pages", true).AsBool();
        set => Set("wheel", "pack_pages", value);
    }

    /// <summary>How the wheel opens: held (let go to send, as the game has it) or tapped open and tapped again to send.</summary>
    public enum OpenMode
    {
        Hold,
        Toggle,
    }

    /// <summary>The key or mouse button that opens the wheel ("key:&lt;physical keycode&gt;", "mouse:&lt;button&gt;"); "" for the game's.</summary>
    public static string WheelKey
    {
        get => Cfg.GetValue("wheel", "key", "").AsString();
        set => Set("wheel", "key", value);
    }

    public static OpenMode Open
    {
        get => Cfg.GetValue("wheel", "open", "hold").AsString() == "toggle" ? OpenMode.Toggle : OpenMode.Hold;
        set => Set("wheel", "open", value == OpenMode.Toggle ? "toggle" : "hold");
    }

    public const int SmallestSize = 50, LargestSize = 200;

    /// <summary>How big emotes show on screen, every one from any source, in percent of the game's size (100).</summary>
    public static int EmoteSize
    {
        get => Math.Clamp(Cfg.GetValue("screen", "size", 100).AsInt32(), SmallestSize, LargestSize);
        set => Set("screen", "size", Math.Clamp(value, SmallestSize, LargestSize));
    }

    /// <summary>The most emotes on screen at once before the oldest go early; 0 for no limit.</summary>
    public static int MostOnScreen
    {
        get => Math.Max(0, Cfg.GetValue("screen", "most", 0).AsInt32());
        set => Set("screen", "most", Math.Max(0, value));
    }

    /// <summary>Your own wheels: eight "pack/emote" keys each, clockwise from the right, "" for an empty slot.</summary>
    public static List<string[]> Wheels
    {
        get
        {
            var wheels = new List<string[]>();
            foreach (string line in List("wheel", "custom"))
            {
                string[] slots = line.Split('|');
                Array.Resize(ref slots, Slots);
                wheels.Add(slots.Select(s => s ?? "").ToArray());
            }
            return wheels;
        }
        set
        {
            Put("wheel", "custom", value.Select(w => string.Join('|', w.Take(Slots).Concat(Enumerable.Repeat("", Math.Max(0, Slots - w.Length))))).ToArray());
            Save();
        }
    }

    /// <summary>An emote bind: a key (as <see cref="Wheel.EmoteBinds"/> writes it, "" for none yet) and the "pack/emote" it sends.</summary>
    public sealed record Bind(string Key, string Emote);

    private static List<Bind>? _binds;

    /// <summary>Your emote binds, in the order you made them. A copy: set it back to save.</summary>
    public static List<Bind> Binds
    {
        get
        {
            _binds ??= List("binds", "list").Select(line => line.Split('|', 2)).Select(p => new Bind(p[0], p.Length > 1 ? p[1] : "")).ToList();
            return new List<Bind>(_binds);
        }
        set
        {
            _binds = new List<Bind>(value);
            Put("binds", "list", value.Select(b => b.Key + "|" + b.Emote).ToArray());
            Save();
        }
    }

    /// <summary>
    /// The page last used with <paramref name="character"/> (a character's model id), by key, so the wheel reopens there;
    /// with no character, or none used with it yet, the page last used at all.
    /// </summary>
    public static string LastPage(string? character)
    {
        string mine = string.IsNullOrEmpty(character) ? "" : Cfg.GetValue("last_page", character, "").AsString();
        return mine != "" ? mine : Cfg.GetValue("wheel", "last_page", "").AsString();
    }

    /// <summary>Whether <paramref name="character"/> has a page of its own remembered.</summary>
    public static bool HasLastPage(string? character) =>
        !string.IsNullOrEmpty(character) && Cfg.GetValue("last_page", character, "").AsString() != "";

    public static void SetLastPage(string? character, string page)
    {
        Cfg.SetValue("wheel", "last_page", page);
        if (!string.IsNullOrEmpty(character))
        {
            Cfg.SetValue("last_page", character, page);
        }
        Save();
    }

    private static string[] List(string section, string key) => Cfg.GetValue(section, key, Array.Empty<string>()).AsStringArray();

    private static string[] With(string[] list, string id, bool present) =>
        present ? list.Contains(id) ? list : list.Append(id).ToArray() : list.Where(x => x != id).ToArray();

    private static void Put(string section, string key, string[] value) => Cfg.SetValue(section, key, value);

    private static void Set(string section, string key, Variant value)
    {
        Cfg.SetValue(section, key, value);
        Save();
    }

    private static void Save()
    {
        DirAccess.MakeDirRecursiveAbsolute(Dir);
        Cfg.Save(FilePath);
    }
}
