using System.Reflection;
using MegaCrit.Sts2.Core.Modding;

namespace EmoteWheel.Sources;

internal static class ModNames
{
    /// <summary>The loaded mod an assembly belongs to.</summary>
    public static Mod? Of(Assembly? assembly) =>
        assembly == null ? null : ModManager.GetLoadedMods().FirstOrDefault(m => m.assemblies.Contains(assembly));

    /// <summary>"CZN - Nine (Character)" -> "Nine"; other names as they are.</summary>
    public static string Short(string name)
    {
        string n = name.Trim();
        int dash = n.IndexOf(" - ", StringComparison.Ordinal);
        if (dash >= 0 && dash <= 6)
        {
            n = n[(dash + 3)..];
        }
        int paren = n.IndexOf(" (", StringComparison.Ordinal);
        return paren > 0 ? n[..paren] : n;
    }
}
