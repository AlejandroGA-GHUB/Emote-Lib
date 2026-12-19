using MegaCrit.Sts2.Core.Entities.Multiplayer;

namespace EmoteWheel.Emotes;

/// <summary>The game's eight reactions: their pictures and the names packs use for them.</summary>
internal static class Reactions
{
    public static readonly (ReactionType Type, string Id, string Name, string Path)[] All =
    {
        (ReactionType.Exclamation, "exclamation", "Exclamation", "res://images/ui/emote/exclaim.png"),
        (ReactionType.Skull, "skull", "Skull", "res://images/ui/emote/skull.png"),
        (ReactionType.ThumbDown, "thumb_down", "Thumbs Down", "res://images/ui/emote/thumb_down.png"),
        (ReactionType.SadSlime, "sad_slime", "Sad Slime", "res://images/ui/emote/slime_sad.png"),
        (ReactionType.QuestionMark, "question", "Question", "res://images/ui/emote/question.png"),
        (ReactionType.Heart, "heart", "Heart", "res://images/ui/emote/heart.png"),
        (ReactionType.ThumbUp, "thumb_up", "Thumbs Up", "res://images/ui/emote/thumb_up.png"),
        (ReactionType.HappyCultist, "happy_cultist", "Happy Cultist", "res://images/ui/emote/happy_cultist.png"),
    };

    public static ReactionType? FromPath(string? path)
    {
        foreach (var r in All)
        {
            if (r.Path == path)
            {
                return r.Type;
            }
        }
        return null;
    }

    /// <summary>"heart", "Heart", "thumb_up", "ThumbUp"...: a pack's fallback by name.</summary>
    public static ReactionType? FromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }
        string n = name.Replace("_", "").Replace(" ", "").Replace("-", "");
        foreach (var r in All)
        {
            if (string.Equals(r.Id.Replace("_", ""), n, StringComparison.OrdinalIgnoreCase) || string.Equals(r.Type.ToString(), n, StringComparison.OrdinalIgnoreCase))
            {
                return r.Type;
            }
        }
        return null;
    }

    public static bool IsValid(ReactionType type) => type is > ReactionType.None and <= ReactionType.HappyCultist;
}
