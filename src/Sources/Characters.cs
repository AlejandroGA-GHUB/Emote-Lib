using MegaCrit.Sts2.Core.Entities.Players;

namespace EmoteWheel.Sources;

/// <summary>Telling characters apart by name, for packs that belong to one.</summary>
internal static class Characters
{
    /// <summary>The player's character's model id ("BELLONA"), to remember things per character; null without one.</summary>
    public static string? Key(Player? player)
    {
        try
        {
            return player?.Character?.Id.Entry;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// True for a player whose character is any of <paramref name="names"/>: its class's full name
    /// ("LoneCrescentBellona.Character.Bellona"), its class name, or its model id ("BELLONA"), case ignored.
    /// </summary>
    public static Func<Player, bool>? Match(IEnumerable<string>? names)
    {
        var set = new HashSet<string>(names?.Where(n => !string.IsNullOrWhiteSpace(n)) ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        if (set.Count == 0)
        {
            return null;
        }
        return player =>
        {
            object? character = player.Character;
            if (character == null)
            {
                return false;
            }
            Type type = character.GetType();
            return set.Contains(type.FullName ?? "") || set.Contains(type.Name) || set.Contains(player.Character.Id.Entry);
        };
    }
}
