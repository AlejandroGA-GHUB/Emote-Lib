using EmoteWheel.Emotes;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace EmoteWheel.Settings;

/// <summary>
/// "EmoteLib": a tab in the game's settings screen (main menu and pause menu alike), split in two by a pair of tabs of
/// its own. Settings: opening the wheel (its key, hold or tap, a page per pack: <see cref="OpeningSection"/>), emotes on
/// screen (<see cref="ScreenSection"/>) and the packs as cards with their On / Off / Muted choice (<see cref="PackList"/>).
/// Make Your Wheels: the builder for your own wheels and emote binds (<see cref="WheelEditor"/>). Its tickbox is a copy
/// of the game's Fast Mode one, which the patches below point at EmoteLib's setting instead of the game's.
/// </summary>
[HarmonyPatch(typeof(NSettingsTabManager), nameof(NSettingsTabManager._Ready))]
internal static class SettingsTab
{
    internal sealed record Templates(Control Row, Control Label, NTickbox Tickbox, ColorRect Divider, Font Font, int FontSize);

    // by node instance id (never reused), for the screen's lifetime
    private static readonly Dictionary<ulong, (Func<bool> Get, Action<bool> Set)> Ticks = new();

    private const Node.DuplicateFlags Copy = Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts | Node.DuplicateFlags.UseInstantiation;

    private static void Postfix(NSettingsTabManager __instance)
    {
        try
        {
            Build(__instance);
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} Settings tab skipped ({e.Message}).");
        }
    }

    private static void Build(NSettingsTabManager mgr)
    {
        Node screen = mgr.GetParent();
        var soundTab = mgr.GetNode<NSettingsTab>("Sound");
        var soundPanel = screen.GetNode<NSettingsPanel>("%SoundSettings");
        Control general = screen.GetNode<Control>("%GeneralSettings");
        Control fastRow = general.GetNode<Control>("VBoxContainer/FastMode");
        Control label = fastRow.GetNode<Control>("Label");
        (Font font, int size) = FontOf(label);
        font = LocaleFont() ?? font;
        var t = new Templates(
            fastRow,
            label,
            fastRow.GetNode<NTickbox>("FastModeTickbox"),
            general.GetNode<ColorRect>("VBoxContainer/CombatSpeedDivider"),
            font,
            size);

        var panel = (NSettingsPanel)soundPanel.Duplicate((int)Copy);
        panel.Name = "EmoteWheelSettings";
        panel.UniqueNameInOwner = false;
        panel.Visible = false;
        VBoxContainer box = panel.GetNode<VBoxContainer>("VBoxContainer");
        foreach (Node old in box.GetChildren())
        {
            box.RemoveChild(old);
            old.Free();
        }

        // two tabs of its own, so the wheel builder is a click away rather than at the bottom of a long page
        int gap = box.GetThemeConstant("separation");
        var settings = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var wheels = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        settings.AddThemeConstantOverride("separation", gap);
        wheels.AddThemeConstantOverride("separation", gap);
        box.AddChild(Inset(t, Tabs(t, panel, settings, wheels)));
        box.AddChild(settings);
        box.AddChild(wheels);

        Header(settings, t, Text.Get("EW_OPENING"), divider: false);
        settings.AddChild(Inset(t, new OpeningSection(t, TickBox(t, "EW_PACK_PAGES", () => EmoteSettings.PackPages, on => EmoteSettings.PackPages = on)).Root));

        Header(settings, t, Text.Get("EW_ON_SCREEN"));
        settings.AddChild(Inset(t, new ScreenSection(t).Root));

        Header(settings, t, Text.Get("EW_PACKS"));
        if (EmoteRegistry.Packs.Count == 0)
        {
            Note(settings, t, Text.Get("EW_NO_PACKS"));
        }
        else
        {
            settings.AddChild(Inset(t, new PackList(t).Root));
        }

        Note(wheels, t, Text.Get("EW_WHEELS_DESCRIPTION"));
        wheels.AddChild(new WheelEditor(t).Root);

        soundPanel.GetParent().AddChild(panel);
        // The game's panel takes its length once, in _Ready, when nothing here is laid out yet: wrapped text with no width
        // counts every word as a line and the page scrolls far past its end. So it measures again whenever what's on it
        // changes size (text settling, a pack opened, a wheel added) and whenever it's shown.
        box.MinimumSizeChanged += () => Fit(panel);
        panel.VisibilityChanged += () =>
        {
            if (panel.Visible)
            {
                Fit(panel);
            }
        };

        var tab = (NSettingsTab)soundTab.Duplicate((int)Copy);
        tab.Name = "EmoteWheelConfig";
        mgr.AddChild(tab);
        mgr.MoveChild(tab, mgr.GetNode("RightTabIcon").GetIndex());
        tab.SetLabel(Text.Get("EW_TAB"));
        Traverse.Create(mgr).Field("_tabs").GetValue<Dictionary<NSettingsTab, NSettingsPanel>>()[tab] = panel;
        tab.Connect(NClickableControl.SignalName.Released, Callable.From<NSettingsTab>(sel => Traverse.Create(mgr).Method("SwitchTabTo", sel).GetValue()));
    }

    /// <summary>The game's own font for the player's language where it swaps one in (Chinese, Japanese, Korean, Thai, Cyrillic...), else null.</summary>
    internal static Font? LocaleFont()
    {
        try
        {
            return LocManager.Instance is { } loc ? FontManager.GetSubstituteFont(loc.Language, FontType.Regular) : null;
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} No font for the game's language: {e.Message}");
            return null;
        }
    }

    private static (Font, int) FontOf(Control label)
    {
        if (label is RichTextLabel rich)
        {
            return (rich.GetThemeFont("normal_font"), rich.GetThemeFontSize("normal_font_size"));
        }
        return (label.GetThemeFont("font"), label.GetThemeFontSize("font_size"));
    }

    internal static Label Label(Templates t, string text, float scale = 1f)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", t.Font);
        label.AddThemeFontSizeOverride("font_size", Mathf.RoundToInt(t.FontSize * scale));
        return label;
    }

    /// <summary>The tab shown last, kept while the game runs, so the settings reopen where they were left.</summary>
    private static int _shownTab;

    /// <summary>
    /// The page's own two tabs: big buttons side by side, each with its name and a line on what's in it; the chosen one
    /// filled in gold. Choosing one shows its part, has the game's panel measure itself again (it sizes itself only when it
    /// first shows, so a shorter tab would leave room to scroll past its end) and goes back to the top.
    /// </summary>
    private static Control Tabs(Templates t, NSettingsPanel panel, params Control[] parts)
    {
        string[] names = { "EW_TAB_SETTINGS", "EW_TAB_WHEELS" };
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);
        var buttons = new List<(Button Button, Label Name, Label Sub)>();
        void Show(int chosen, bool scroll)
        {
            _shownTab = chosen;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Visible = i == chosen;
                (Button button, Label name, Label sub) = buttons[i];
                if (i == chosen)
                {
                    Ui.Chosen(button, Ui.Gold, Ui.Dark);
                    name.AddThemeColorOverride("font_color", Ui.Dark);
                    sub.AddThemeColorOverride("font_color", new Color(0.23f, 0.18f, 0.07f));
                }
                else
                {
                    Ui.Plain(button);
                    name.AddThemeColorOverride("font_color", Ui.Cream);
                    sub.AddThemeColorOverride("font_color", Ui.Dim);
                }
            }
            if (scroll)
            {
                Callable.From(() => Remeasure(panel)).CallDeferred();
            }
        }
        for (int i = 0; i < parts.Length; i++)
        {
            int index = i;
            Button button = Ui.Button(t, "", () => Show(index, true), 1f, new Vector2(0f, 104f));
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var text = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
            text.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            text.OffsetLeft = 24f;
            text.OffsetRight = -24f;
            text.AddThemeConstantOverride("separation", 2);
            Label name = Ui.Text(t, Text.Get(names[i]), 1.2f);
            Label sub = Ui.Text(t, Text.Get(names[i] + "_SUB"), 0.8f);
            name.MouseFilter = sub.MouseFilter = Control.MouseFilterEnum.Ignore;
            sub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            text.AddChild(name);
            text.AddChild(sub);
            button.AddChild(text);
            row.AddChild(button);
            buttons.Add((button, name, sub));
        }
        Show(Math.Clamp(_shownTab, 0, parts.Length - 1), false);
        return row;
    }

    private static readonly HashSet<ulong> Fitting = new();

    /// <summary>The game's panel sizes itself again at the end of the frame, once however many changes asked for it.</summary>
    private static void Fit(NSettingsPanel panel)
    {
        if (!Fitting.Add(panel.GetInstanceId()))
        {
            return;
        }
        Callable.From(() =>
        {
            Fitting.Remove(panel.GetInstanceId());
            if (GodotObject.IsInstanceValid(panel) && panel.IsInsideTree())
            {
                try
                {
                    panel.Call("RefreshSize");
                }
                catch (Exception e)
                {
                    Log.Warn($"{ModEntry.LogTag} The settings page kept its old length ({e.Message}).");
                }
            }
        }).CallDeferred();
    }

    /// <summary>The game's panel sizes itself again, and its scroller goes back to the top.</summary>
    private static void Remeasure(NSettingsPanel panel)
    {
        if (!GodotObject.IsInstanceValid(panel))
        {
            return;
        }
        try
        {
            panel.Call("RefreshSize");
            for (Node? n = panel.GetParent(); n != null; n = n.GetParent())
            {
                if (n is NScrollableContainer scroller)
                {
                    scroller.InstantlyScrollToTop();
                    break;
                }
            }
        }
        catch (Exception e)
        {
            Log.Warn($"{ModEntry.LogTag} The settings page kept its old length ({e.Message}).");
        }
    }

    /// <summary>A section title: a divider, then the title a little larger than the rows' labels.</summary>
    private static void Header(VBoxContainer box, Templates t, string title, bool divider = true)
    {
        if (divider)
        {
            box.AddChild((Node)t.Divider.Duplicate((int)Copy));
        }
        Label label = Label(t, title, 1.15f);
        label.AddThemeColorOverride("font_color", new Color(0.94f, 0.82f, 0.52f));
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_left", t.Row.GetThemeConstant("margin_left"));
        margin.AddChild(label);
        box.AddChild(margin);
    }

    private static void Note(VBoxContainer box, Templates t, string text)
    {
        Label label = Label(t, text, 0.8f);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.AddThemeColorOverride("font_color", new Color(0.8f, 0.8f, 0.8f, 0.85f));
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", t.Row.GetThemeConstant("margin_left"));
        margin.AddThemeConstantOverride("margin_right", t.Row.GetThemeConstant("margin_right"));
        margin.AddThemeConstantOverride("margin_bottom", 6);
        margin.AddChild(label);
        box.AddChild(margin);
    }

    /// <summary>The page's side margins round <paramref name="content"/>, as the game's rows have them.</summary>
    private static Control Inset(Templates t, Control content)
    {
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_left", t.Row.GetThemeConstant("margin_left"));
        margin.AddThemeConstantOverride("margin_right", t.Row.GetThemeConstant("margin_right"));
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        margin.AddChild(content);
        return margin;
    }

    /// <summary>A copy of the game's Fast Mode tickbox that reads and writes one of EmoteLib's settings.</summary>
    private static NTickbox TickBox(Templates t, string key, Func<bool> get, Action<bool> set)
    {
        var tick = (NTickbox)t.Tickbox.Duplicate((int)Copy);
        tick.Name = key + "Tickbox";
        Ticks[tick.GetInstanceId()] = (get, set);
        return tick;
    }

    // --- Fast Mode's copies ---

    private static readonly System.Reflection.MethodInfo TickConnect = AccessTools.Method(typeof(NSettingsTickbox), "ConnectSignals");

    [HarmonyPatch(typeof(NFastModeTickbox))]
    private static class TickPatches
    {
        [HarmonyPrefix]
        [HarmonyPatch(nameof(NFastModeTickbox._Ready))]
        private static bool Ready(NFastModeTickbox __instance)
        {
            if (!Ticks.TryGetValue(__instance.GetInstanceId(), out var s))
            {
                return true;
            }
            TickConnect.Invoke(__instance, null);
            __instance.IsTicked = s.Get();
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(NFastModeTickbox.SetFromSettings))]
        private static bool FromSettings(NFastModeTickbox __instance)
        {
            if (!Ticks.TryGetValue(__instance.GetInstanceId(), out var s))
            {
                return true;
            }
            __instance.IsTicked = s.Get();
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch("OnTick")]
        private static bool On(NFastModeTickbox __instance) => Toggle(__instance, true);

        [HarmonyPrefix]
        [HarmonyPatch("OnUntick")]
        private static bool Off(NFastModeTickbox __instance) => Toggle(__instance, false);

        private static bool Toggle(NFastModeTickbox box, bool on)
        {
            if (!Ticks.TryGetValue(box.GetInstanceId(), out var s))
            {
                return true;
            }
            s.Set(on);
            return false;
        }
    }
}
