using System.Text;

public static class GameControls
{
    public static readonly (string key, string action)[] List =
    {
        ("W A S D",     "Move"),
        ("Mouse",       "Look around"),
        ("Shift",       "Sprint"),
        ("Space",       "Jump"),
        ("Z",           "Dodge"),
        ("Left Click",  "Sword attack"),
        ("F",           "Throw a rock"),
        ("Right Click", "Place a rock"),
        ("Q",           "Throw holy water"),
        ("R (hold)",    "Pray"),
        ("E",           "Talk / interact / pet Fidelis / refill holy water"),
        ("Tab",         "Leave conversation"),
        ("Esc or P",    "Pause"),
    };

    public static string AsText(string title)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(title)) sb.Append("<b>").Append(title).Append("</b>\n\n");
        foreach (var (key, action) in List)
            sb.Append("<b>").Append(key).Append("</b>   ").Append(action).Append('\n');
        return sb.ToString();
    }
}