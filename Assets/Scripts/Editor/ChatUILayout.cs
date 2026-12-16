#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class ChatUILayout
{
    const string UndoName = "Layout NPC Chat UI";

    [MenuItem("Tools/Deliverance/Layout NPC Chat UI")]
    public static void Layout()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Layout NPC Chat UI",
                "Stop Play mode first. Changes made during Play mode are thrown away when you stop.", "OK");
            return;
        }

        var panel = Find<RectTransform>("ChatPanel");
        var npcText = Find<TextMeshProUGUI>("NpcText");
        var input = Find<TMP_InputField>("PlayerInput");
        var prompt = Find<TextMeshProUGUI>("InteractPrompt");

        string missing = "";
        if (panel == null) missing += "\n- ChatPanel";
        if (npcText == null) missing += "\n- NpcText";
        if (input == null) missing += "\n- PlayerInput";
        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog("Layout NPC Chat UI",
                "Couldn't find these objects in the open scene (check the names):" + missing, "OK");
            return;
        }

        LayoutPanel(panel);
        LayoutNpcText(npcText);
        LayoutInput(input);
        LayoutLeaveHint(panel);
        if (prompt != null) LayoutPrompt(prompt);

        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Debug.Log("[ChatUILayout] NPC chat UI laid out. Save the scene (Cmd+S / Ctrl+S) to keep it.");
    }

    static void LayoutPanel(RectTransform panel)
    {
        SetRect(panel, new Vector2(0.18f, 0.03f), new Vector2(0.82f, 0.27f), Vector2.zero, Vector2.zero);

        var panelImage = panel.GetComponent<Image>();
        if (panelImage != null)
        {
            Undo.RecordObject(panelImage, UndoName);
            panelImage.color = new Color(0.08f, 0.07f, 0.06f, 0.85f);
        }
        AddShadow(panel.gameObject, new Color(0f, 0f, 0f, 0.6f), new Vector2(6f, -6f));
    }

    static void LayoutNpcText(TextMeshProUGUI npcText)
    {
        SetRect(npcText.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 1f),
                new Vector2(24f, 0f), new Vector2(-230f, -14f));

        Undo.RecordObject(npcText, UndoName);
        npcText.enableAutoSizing = true;
        npcText.fontSizeMin = 18f;
        npcText.fontSizeMax = 30f;
        npcText.alignment = TextAlignmentOptions.TopLeft;
        npcText.color = Color.white;
    }

    static void LayoutInput(TMP_InputField input)
    {
        SetRect((RectTransform)input.transform, new Vector2(0f, 0f), new Vector2(1f, 0.34f),
                new Vector2(20f, 14f), new Vector2(-20f, -4f));

        Undo.RecordObject(input, UndoName);
        if (input.textComponent != null) Undo.RecordObject(input.textComponent, UndoName);
        if (input.placeholder != null) Undo.RecordObject(input.placeholder, UndoName);

        input.lineType = TMP_InputField.LineType.SingleLine;
        input.pointSize = 24f;

        if (input.textComponent != null)
            input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;

        if (input.placeholder is TMP_Text placeholder)
        {
            placeholder.text = "Type here and press Enter...";
            placeholder.fontStyle = FontStyles.Italic;
            placeholder.alignment = TextAlignmentOptions.MidlineLeft;
        }
    }

    static void LayoutLeaveHint(RectTransform panel)
    {
        var hint = Find<TextMeshProUGUI>("LeaveHint");
        if (hint == null)
        {
            var go = new GameObject("LeaveHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(go, UndoName);
            go.layer = panel.gameObject.layer;
            go.transform.SetParent(panel, false);
            hint = go.GetComponent<TextMeshProUGUI>();
        }

        SetRect(hint.rectTransform, new Vector2(0.6f, 0.82f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(-16f, -8f));

        Undo.RecordObject(hint, UndoName);
        hint.text = "Press Tab to stop talking";
        hint.fontSize = 18f;
        hint.enableAutoSizing = false;
        hint.alignment = TextAlignmentOptions.TopRight;
        hint.color = new Color(1f, 1f, 1f, 0.6f);
        hint.raycastTarget = false;
    }

    static void LayoutPrompt(TextMeshProUGUI prompt)
    {
        SetRect(prompt.rectTransform, new Vector2(0.3f, 0.06f), new Vector2(0.7f, 0.13f),
                Vector2.zero, Vector2.zero);

        Undo.RecordObject(prompt, UndoName);
        prompt.enableAutoSizing = true;
        prompt.fontSizeMin = 18f;
        prompt.fontSizeMax = 30f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.color = Color.white;
        AddShadow(prompt.gameObject, new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));
    }

    static T Find<T>(string objectName) where T : Component
    {
        foreach (var c in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.gameObject.name == objectName) return c;
        return null;
    }

    static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        Undo.RecordObject(rt, UndoName);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        rt.localScale = Vector3.one;
    }

    static void AddShadow(GameObject go, Color color, Vector2 distance)
    {
        var shadow = go.GetComponent<Shadow>();
        if (shadow == null) shadow = Undo.AddComponent<Shadow>(go);
        else Undo.RecordObject(shadow, UndoName);
        shadow.effectColor = color;
        shadow.effectDistance = distance;
    }
}
#endif