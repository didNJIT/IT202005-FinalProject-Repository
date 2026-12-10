using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Put this on a text object inside your pause menu panel.
// It fills the text with every control from GameControls when the game starts.
// Works with a TextMeshPro text or a legacy UI Text.
public class ControlsListUI : MonoBehaviour
{
    [SerializeField] private string title = "Controls";

    void Awake()
    {
        string text = GameControls.AsText(title);

        var tmp = GetComponent<TMP_Text>();
        if (tmp != null)
        {
            tmp.richText = true;
            tmp.text = text;
            return;
        }

        var legacy = GetComponent<Text>();
        if (legacy != null)
        {
            legacy.supportRichText = true;
            legacy.text = text;
            return;
        }

        Debug.LogWarning("ControlsListUI: put this on a TextMeshPro or UI Text object.", this);
    }
}
