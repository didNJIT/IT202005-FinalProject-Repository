// One place for every key binding and what it does.
// The pause menu (ControlsListUI) reads this list, so if you change a key
// in a script (like RockThrower), change it here too and the menu updates.
//
// Add a line here when you build a new ability (Holy Push, Pray, Dodge...).
public static class GameControls
{
    public static readonly (string key, string action)[] List =
    {
        ("W A S D",     "Move"),
        ("Mouse",       "Look around"),
        ("Shift",       "Sprint"),
        ("Space",       "Jump"),
        ("Left Click",  "Sword attack"),
        ("Right Click", "place rock"),
        ("F",           "Throw a rock"),
        ("z",           "Dodge"),
        ("Q",           "Throw holy water (3 flasks)"),
        ("E",           "Talk / interact / refill holy water"),
        ("Esc",         "Pause"),
        ("R (hold)",    "Pray"),
        ("Tab",         "Leave conversation"),
        ("P",           "Pause (alternate)"),

        // Coming later (uncomment as you build them):
        // ("Right Click", "Raise shield"),
        // ("Q",           "Holy Push"),
        // ("R",           "Consecrated Ground"),
        // ("Tab",         "Command Fidelis"),
        // ("Ctrl",        "Dodge"),
    };

    // Formatted for a UI text box: key in bold, then what it does.
    public static string AsText(string title)
    {
        var sb = new System.Text.StringBuilder();
        if (!string.IsNullOrEmpty(title)) sb.Append("<b>").Append(title).Append("</b>\n\n");
        foreach (var (key, action) in List)
            sb.Append("<b>").Append(key).Append("</b>   ").Append(action).Append('\n');
        return sb.ToString();
    }
}
