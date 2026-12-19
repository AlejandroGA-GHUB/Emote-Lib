using System.Reflection;
using System.Reflection.Emit;
using EmoteWheel.Emotes;
using EmoteWheel.Settings;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Reaction;
using MegaCrit.Sts2.Core.Runs;

namespace EmoteWheel.Wheel;

/// <summary>
/// The co-op reaction wheel (hold V), with pages: scroll while it's open to turn them. The game's reactions stay the game's
/// (its own slices, sent its own way); every other emote is drawn over the slice and sent by EmoteLib. The game only
/// opens it in multiplayer; here it opens in a singleplayer run too, wherever you are, and its emotes show just for you.
/// Anything going wrong leaves the game's wheel as it was.
/// </summary>
internal static class WheelPatches
{
    internal static readonly string[] Wedges = { "RightWedge", "DownRightWedge", "DownWedge", "DownLeftWedge", "LeftWedge", "UpLeftWedge", "UpWedge", "UpRightWedge" };

    private const float OnWheel = 126f, Outward = 14f;

    private static readonly AccessTools.FieldRef<NReactionWheel, NReactionWheelWedge?> Selected = AccessTools.FieldRefAccess<NReactionWheel, NReactionWheelWedge?>("_selectedWedge");
    private static readonly AccessTools.FieldRef<NReactionWheel, Player?> Me = AccessTools.FieldRefAccess<NReactionWheel, Player?>("_localPlayer");
    private static readonly AccessTools.FieldRef<NReactionWheel, Vector2> Center = AccessTools.FieldRefAccess<NReactionWheel, Vector2>("_centerPosition");

    private static State? _state;
    private static bool _broken;

    private sealed class State
    {
        public readonly NReactionWheel Wheel;
        private readonly NReactionWheelWedge[] _wedges;
        private readonly TextureRect[] _icons;
        private readonly ReactionType?[] _vanilla;
        private readonly EmoteView?[] _views;
        private readonly PageInfo _info;
        private List<WheelPage> _pages = new();
        private int _index;

        public bool WasOpen;

        public State(NReactionWheel wheel)
        {
            Wheel = wheel;
            _wedges = Wedges.Select(w => wheel.GetNode<NReactionWheelWedge>(w)).ToArray();
            _icons = _wedges.Select(w => w.GetNode<TextureRect>("TextureRect")).ToArray();
            _vanilla = _icons.Select(i => Reactions.FromPath(i.Texture?.ResourcePath)).ToArray();   // before anything changes them
            _views = new EmoteView?[_wedges.Length];
            _info = new PageInfo(wheel);
        }

        public WheelPage? Page => _index < _pages.Count ? _pages[_index] : null;

        public void Open()
        {
            _pages = WheelPages.Build(_vanilla);
            _index = WheelPages.Start(_pages, Me(Wheel));
            Render();
        }

        public void Turn(int step)
        {
            if (_pages.Count < 2)
            {
                return;
            }
            _index = (int)Mathf.PosMod(_index + step, _pages.Count);
            Render();
        }

        private void Render()
        {
            WheelPage? page = Page;
            for (int i = 0; i < _wedges.Length; i++)
            {
                if (_views[i] is { } old && GodotObject.IsInstanceValid(old.Root))
                {
                    old.Root.QueueFree();
                }
                _views[i] = null;
                Emote? emote = page?.Slots.ElementAtOrDefault(i);
                if (emote?.Native is { } native)
                {
                    _icons[i].Texture = ResourceLoader.Load<Texture2D>(Reactions.All.First(r => r.Type == native).Path);
                    _icons[i].Visible = true;
                    continue;
                }
                _icons[i].Visible = false;
                if (emote == null)
                {
                    continue;
                }
                EmoteView view = _views[i] = emote.Visual.Create(OnWheel);
                view.Root.Position = _wedges[i].Size * 0.5f + new Vector2(Outward, 0f);   // a slice points along its x axis
                view.Root.Rotation = -_wedges[i].Rotation;   // upright
                _wedges[i].AddChild(view.Root);
            }
            _info.Show(page?.Name ?? "", _index, _pages.Count);
        }

        /// <summary>The emote pointed at moves; the others rest.</summary>
        public void Tick()
        {
            NReactionWheelWedge? selected = Selected(Wheel);
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] is { } v)
                {
                    bool on = _wedges[i] == selected;
                    if (on && !v.Playing)
                    {
                        v.Time = 0f;
                    }
                    v.Playing = on;
                }
            }
        }

        public Emote? Pointed
        {
            get
            {
                int i = Array.IndexOf(_wedges, Selected(Wheel));
                return i >= 0 ? Page?.Slots.ElementAtOrDefault(i) : null;
            }
        }

        /// <summary>Put the game's wheel back as it was.</summary>
        public void Restore()
        {
            for (int i = 0; i < _wedges.Length; i++)
            {
                if (_views[i] is { } v && GodotObject.IsInstanceValid(v.Root))
                {
                    v.Root.QueueFree();
                }
                if (_vanilla[i] is { } t)
                {
                    _icons[i].Texture = ResourceLoader.Load<Texture2D>(Reactions.All.First(r => r.Type == t).Path);
                }
                _icons[i].Visible = true;
            }
            _info.Show("", 0, 0);
        }
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try
        {
            _state?.Restore();
        }
        catch
        {
            // nothing more to undo
        }
        _state = null;
        Log.Warn($"{ModEntry.LogTag} The wheel is left to the game ({e.Message}).");
    }

    [HarmonyPatch(typeof(NReactionWheel), nameof(NReactionWheel._Input))]
    private static class InputPatch
    {
        /// <summary>
        /// While the wheel is open, scrolling turns its page (and does nothing else). Opened by a tap (Settings: Tap to
        /// Toggle), it stays open when the key is let go, and sends on the next tap or a click; Esc closes it.
        /// </summary>
        private static bool Prefix(NReactionWheel __instance, InputEvent inputEvent)
        {
            if (EmoteBinds.Try(__instance, inputEvent))
            {
                __instance.GetViewport().SetInputAsHandled();   // the key is the bind's alone
                return false;
            }
            if (!_broken && __instance.Visible && EmoteSettings.Open == EmoteSettings.OpenMode.Toggle && Toggle(__instance, inputEvent))
            {
                __instance.GetViewport().SetInputAsHandled();
                return false;
            }
            if (_broken || !__instance.Visible || inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } scroll)
            {
                return true;
            }
            if (scroll.Pressed && _state?.Wheel == __instance)
            {
                try
                {
                    _state.Turn(scroll.ButtonIndex == MouseButton.WheelDown ? 1 : -1);
                }
                catch (Exception e)
                {
                    Fail(e);
                }
            }
            __instance.GetViewport().SetInputAsHandled();
            return false;
        }

        /// <summary>The open wheel in tap mode: true when this event was its to take.</summary>
        private static bool Toggle(NReactionWheel wheel, InputEvent e)
        {
            if (e.IsActionReleased(WheelKey.Action))
            {
                return true;   // stays open
            }
            bool send = (e.IsActionPressed(WheelKey.Action) && !e.IsEcho()) || e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };
            bool close = e.IsActionPressed(MegaCrit.Sts2.Core.ControllerInput.MegaInput.cancel);
            if (!send && !close)
            {
                return false;
            }
            try
            {
                HideWheel(wheel);
                if (send)
                {
                    React(wheel);
                }
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
            return true;
        }

        private static readonly Action<NReactionWheel> HideWheel = AccessTools.MethodDelegate<Action<NReactionWheel>>(AccessTools.Method(typeof(NReactionWheel), "HideWheel"));
        private static readonly Action<NReactionWheel> React = AccessTools.MethodDelegate<Action<NReactionWheel>>(AccessTools.Method(typeof(NReactionWheel), "React"));

        private static void Postfix(NReactionWheel __instance)
        {
            if (_broken)
            {
                return;
            }
            try
            {
                if (_state == null || _state.Wheel != __instance || !GodotObject.IsInstanceValid(_state.Wheel))
                {
                    if (!__instance.Visible)
                    {
                        return;
                    }
                    Compat.WheelTakeover.Run();
                    Compat.StrongholdProtocol.Tidy(__instance);   // before the game's own slots are read
                    _state = new State(__instance);
                    Hook(__instance);
                }
                if (__instance.Visible && !_state.WasOpen)
                {
                    _state.Open();
                }
                _state.WasOpen = __instance.Visible;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>
        /// The game opens the wheel only while <see cref="NReactionContainer.InMultiplayer"/>; this asks
        /// <see cref="MayOpen"/> instead, which also says yes during a singleplayer run.
        /// </summary>
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            MethodInfo inMultiplayer = AccessTools.PropertyGetter(typeof(NReactionContainer), nameof(NReactionContainer.InMultiplayer));
            MethodInfo mayOpen = AccessTools.Method(typeof(WheelPatches), nameof(MayOpen));
            int swapped = 0;
            foreach (CodeInstruction c in code)
            {
                if (c.Calls(inMultiplayer))
                {
                    c.opcode = OpCodes.Call;   // the container is on the stack either way
                    c.operand = mayOpen;
                    swapped++;
                }
                yield return c;
            }
            if (swapped == 0)
            {
                Log.Warn($"{ModEntry.LogTag} The wheel stays multiplayer only: the game no longer asks InMultiplayer where expected.");
            }
        }

        private static void Hook(NReactionWheel wheel)
        {
            if (Engine.GetMainLoop() is not SceneTree tree)
            {
                return;
            }
            void Tick()
            {
                if (!GodotObject.IsInstanceValid(wheel) || _state?.Wheel != wheel)
                {
                    tree.ProcessFrame -= Tick;
                }
                else if (wheel.Visible)
                {
                    _state.Tick();
                }
            }
            tree.ProcessFrame += Tick;
        }
    }

    /// <summary>Whether the wheel may open: in multiplayer, as the game has it, and in a singleplayer run.</summary>
    public static bool MayOpen(NReactionContainer container) =>
        container.InMultiplayer || (!_broken && RunManager.Instance is { IsInProgress: true });

    [HarmonyPatch(typeof(NReactionWheel), "React")]
    private static class ReactPatch
    {
        private static bool Prefix(NReactionWheel __instance)
        {
            if (_broken || _state == null || _state.Wheel != __instance)
            {
                return true;
            }
            try
            {
                if (_state.Page is { } page)
                {
                    EmoteSettings.SetLastPage(Sources.Characters.Key(Me(__instance)), page.Key);
                }
                Emote? emote = _state.Pointed;
                if (emote == null)
                {
                    return false;   // an empty slot
                }
                if (emote.Native != null)
                {
                    return true;    // the game's own reaction, sent the game's way
                }
                EmoteNet.Send(emote, Center(__instance));
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }
    }
}
