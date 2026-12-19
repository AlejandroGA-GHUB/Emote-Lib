using System.Text.Json;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;

namespace EmoteWheel.Settings;

/// <summary>
/// Settings text: the game's localization table first (loc/&lt;lang&gt;/settings_ui.json, merged into the game's), English
/// from the mod's own pack when the player's language has no line for it.
/// </summary>
internal static class Text
{
    private const string Table = "settings_ui";

    private static Dictionary<string, string>? _english;

    /// <summary>The line as written: the game's formatter would read "{0}" as one of its own variables and fail.</summary>
    public static string Get(string key)
    {
        try
        {
            if (LocString.Exists(Table, key))
            {
                return new LocString(Table, key).GetRawText();
            }
        }
        catch
        {
            // fall back to English
        }
        return English().TryGetValue(key, out string? s) ? s : key;
    }

    public static string Get(string key, params object[] args) => string.Format(Get(key), args);

    public static HoverTip? Tip(string titleKey, string description)
    {
        try
        {
            return LocString.Exists(Table, titleKey) ? new HoverTip(new LocString(Table, titleKey), description) : null;
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<string, string> English()
    {
        if (_english != null)
        {
            return _english;
        }
        _english = new Dictionary<string, string>();
        try
        {
            string json = Emotes.Assets.Text($"res://{ModEntry.ModId}/localization/eng/{Table}.json");
            _english = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? _english;
        }
        catch
        {
            // keys as they are
        }
        return _english;
    }
}
