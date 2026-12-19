using System.Collections;
using System.Reflection;
using EmoteWheel.Emotes;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;

namespace EmoteWheel.Sources;

/// <summary>
/// The Chaos Zero Nightmare mods' end-turn ping emoticons. Each CZN character mod hands CznCore an emoticon and a test for
/// its character (MultiplayerPingEmoticons.Register), and CznCore shows it in place of the ping's speech bubble. That table
/// is read here, so every CZN character's emoticon (today's and any added later) lands on the wheel as well, named after
/// the mod that registered it. The ping itself is left exactly as CznCore does it. Nothing is copied: the emoticons are
/// played from CznCore's own files, so they're only there when CznCore is.
/// EmoteLib's bundled CZN Emoticons pack has every one of these (and says so by covering CznCore's folder); with it
/// there this page would only repeat it, so it's left out, and those characters' own emoticons are marked in that pack.
/// </summary>
internal static class CznPingSource
{
    public const string PackId = "czn";

    private const string TypeName = "CznCore.Presentation.MultiplayerPingEmoticons";
    private const string SpineFolder = "res://CznCore/multiplayer/ping/";

    public static void Add()
    {
        if (EmoteRegistry.CoveredPaths().Contains(SpineFolder))
        {
            return;
        }
        Type? type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(TypeName, throwOnError: false)).FirstOrDefault(t => t != null);
        if (type == null)
        {
            return;
        }
        if (type.GetField("Characters", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is not IDictionary table)
        {
            Log.Warn($"{ModEntry.LogTag} CznCore is here, but its ping emoticon table has moved: CZN emoticons left off the wheel.");
            return;
        }
        string core = type.Assembly.GetName().Name ?? "CznCore";
        var found = new Dictionary<string, (string Name, List<Func<Player, bool>> Tests)>();
        foreach (DictionaryEntry entry in table)
        {
            if (entry.Key is not string asset || entry.Value is not Delegate test)
            {
                continue;
            }
            string name = Owner(test, type.Assembly) is { } modName ? ModNames.Short(modName) : Pretty(asset);
            Func<Player, bool> applies = p => (bool)test.DynamicInvoke(p)!;
            if (found.TryGetValue(asset, out var already))
            {
                already.Tests.Add(applies);
                found[asset] = (already.Name + " & " + name, already.Tests);
            }
            else
            {
                found[asset] = (name, new List<Func<Player, bool>> { applies });
            }
        }
        if (found.Count == 0)
        {
            return;
        }
        var pack = new EmotePack(PackId, "Chaos Zero Nightmare", "CZN mods' ping emoticons") { SourceKey = "EW_SOURCE_CZN_PINGS" };
        foreach (var (asset, (name, tests)) in found.OrderBy(f => f.Value.Name, StringComparer.OrdinalIgnoreCase))
        {
            bool png = asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            EmoteVisual visual = png ? new TextureVisual($"{Assets.AssemblyPrefix}{core}:{core}.Ping.{asset}") : new SpineVisual($"{SpineFolder}{asset}_data.tres", "touch");
            pack.Emotes.Add(new Emote(pack, Id(asset), name, visual)
            {
                Fallback = ReactionType.Exclamation,
                IsFor = p => tests.Any(t => t(p)),
            });
        }
        Log.Info($"{ModEntry.LogTag} CZN ping emoticons: {string.Join(", ", pack.Emotes.Select(e => $"{e.Name} ({e.Id})"))}.");
        EmoteRegistry.Add(pack);
    }

    /// <summary>
    /// The name of the mod that registered a test. Skins hand over CznCore's own CharacterSkinProfile.AppliesTo, so the
    /// method's assembly is CznCore's; the profile's LogPrefix ("[SerenielDefectSkin]") names the skin mod. A character's
    /// lambda (Nine's "p.Character is Nine") lives in the character mod's own assembly.
    /// </summary>
    private static string? Owner(Delegate test, Assembly core)
    {
        if (test.Target?.GetType().GetProperty("LogPrefix")?.GetValue(test.Target) is string prefix)
        {
            string id = prefix.Trim().Trim('[', ']');
            if (MegaCrit.Sts2.Core.Modding.ModManager.GetLoadedMods().FirstOrDefault(m => m.manifest?.id == id)?.manifest?.name is { } byId)
            {
                return byId;
            }
        }
        foreach (Assembly? asm in new[] { test.Target?.GetType().Assembly, test.Method.DeclaringType?.Assembly })
        {
            if (asm != null && asm != core && ModNames.Of(asm)?.manifest?.name is { } name)
            {
                return name;
            }
        }
        return null;
    }

    private static string Id(string asset) => System.IO.Path.GetFileNameWithoutExtension(asset).ToLowerInvariant();

    private static string Pretty(string asset) => System.IO.Path.GetFileNameWithoutExtension(asset).Replace('_', ' ');
}
