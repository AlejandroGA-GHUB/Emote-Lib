using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Nodes.Reaction;

namespace EmoteWheel.Compat;

/// <summary>
/// Mods that draw their own emotes on the reaction wheel would fight EmoteLib for its slices. Their wheel patches are
/// removed (only those: anything else they do, including showing friends' emotes sent their own way, stays), since their
/// emotes are on EmoteLib's pages already. Today that's Lone Crescent Bellona, whose eight are bundled: her own
/// mod's wheel (up to 1.0.x), or E7 Core's once she runs on it (E7 Core draws every Epic Seven hero's page); and the
/// Stronghold Protocol emoji mod and Emote+, whose emotes are read into packs of their own (<see cref="StrongholdProtocol"/>,
/// <see cref="EmotePlus"/>).
/// </summary>
internal static class WheelTakeover
{
    /// <summary>Harmony ids of mods whose wheel EmoteLib replaces.</summary>
    private static readonly string[] Owners = { "lcb.lonecrescentbellona", "texin.e7core", StrongholdProtocol.HarmonyId, EmotePlus.HarmonyId };

    /// <summary>Safe to call any number of times: it only removes what's still there.</summary>
    public static void Run()
    {
        MethodBase?[] methods =
        {
            AccessTools.Method(typeof(NReactionWheel), nameof(NReactionWheel._Input)),
            AccessTools.Method(typeof(NReactionWheel), "React"),
            AccessTools.Method(typeof(NReactionWheel), nameof(NReactionWheel._Ready)),
            AccessTools.Method(typeof(NReactionWheelWedge), nameof(NReactionWheelWedge.OnSelected)),
            AccessTools.Method(typeof(NReactionWheelWedge), nameof(NReactionWheelWedge.OnDeselected)),
        };
        foreach (MethodBase? method in methods)
        {
            if (method == null || Harmony.GetPatchInfo(method) is not { } info)
            {
                continue;
            }
            foreach (string owner in Owners.Where(info.Owners.Contains))
            {
                try
                {
                    ModEntry.Harmony.Unpatch(method, HarmonyPatchType.All, owner);
                    Log.Info($"{ModEntry.LogTag} {owner}'s wheel patch on {method.Name} handed over to EmoteLib.");
                }
                catch (Exception e)
                {
                    Log.Warn($"{ModEntry.LogTag} Couldn't take {method.Name} over from {owner}: {e.Message}");
                }
            }
        }
    }
}
