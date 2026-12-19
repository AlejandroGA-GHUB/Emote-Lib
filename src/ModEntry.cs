using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace EmoteWheel;

/// <summary>
/// Entry point called by the game's mod loader. Nothing but the game is needed: Harmony ships with it, and every patch
/// class is applied on its own so one that no longer matches the game build is skipped instead of taking the mod down.
/// Emotes are gathered later, the first time anything needs them, so every other mod has registered its own by then.
/// </summary>
[ModInitializer("Init")]
public static class ModEntry
{
    public const string ModId = "EmoteWheel";
    public const string LogTag = "[EmoteWheel]";
    public const string HarmonyId = "emotewheel";

    internal static Harmony Harmony { get; } = new(HarmonyId);

    private static bool _initialized;

    public static void Init()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        int applied = 0, failed = 0;
        foreach (Type type in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (type.GetCustomAttributes(typeof(HarmonyPatch), inherit: true).Length == 0)
            {
                continue;
            }
            try
            {
                new PatchClassProcessor(Harmony, type).Patch();
                applied++;
            }
            catch (Exception ex)
            {
                failed++;
                Log.Error($"{LogTag} Patch {type.Name} skipped: {(ex.InnerException ?? ex).Message}");
            }
        }

        // after every mod has loaded: take the wheel over from mods that replace it themselves
        Callable.From(Compat.WheelTakeover.Run).CallDeferred();
        // the player's key for the wheel, if they chose one
        Callable.From(Wheel.WheelKey.Apply).CallDeferred();
        Log.Info($"{LogTag} Loaded ({applied} patches{(failed > 0 ? $", {failed} skipped" : "")}).");
    }
}
