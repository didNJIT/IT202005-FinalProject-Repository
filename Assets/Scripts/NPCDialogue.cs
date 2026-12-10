using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Click-through NPC dialogue.
// Put this on a child of the NPC (e.g. "TalkZone") that has a Sphere Collider set to Is Trigger.
// Walk into the zone → "Press E to talk" → E starts the talk.
// E, Enter or Left Click shows the next line (or finishes the current one if it's still typing).
// While talking, the player can't move, look, swing or throw.
// The dialogue box builds itself, so no Canvas setup is needed.
[RequireComponent(typeof(Collider))]
public class NPCDialogue : MonoBehaviour
{
    [Header("Who's talking")]
    [SerializeField] private string speakerName = "Nolant";
    [Tooltip("The NPC's root object. It turns to face the player while talking. Leave empty to use this object's parent.")]
    [SerializeField] private Transform npcRoot;

    [Header("What they say (one box per line)")]
    [TextArea(2, 5)]
    [SerializeField] private string[] lines =
    {
        "A knight! Thank heavens. I'm Nolant. I farm the fields at the edge of Saint Aldric's Vale.",
        "Something terrible has happened in the village. Folk are acting strange... like something else is looking out through their eyes.",
        "If you're going in there, warm up here first. Walk with W, A, S and D, and look around with the mouse.",
        "Hold Shift to run, and press Space to jump.",
        "Swing your sword with Left Click. The training dummies over there won't mind a few hits.",
        "Press F to throw a rock. Good for striking from a distance.",
        "Press Q to throw holy water. The flask shatters and splashes everything nearby, and demons take double. You carry three.",
        "When you run low, stand by the holy water on the table and press E to refill. There will be more in town.",
        "Press Esc any time to pause and see these controls again.",
        "When you're ready, follow the path into the village. Father Anselm is waiting by the church. He'll know what's going on.",
        "God be with you, Sir Knight."
    };

    [Header("Feel")]
    [Tooltip("How fast the text types out. 0 = show the whole line at once.")]
    [SerializeField] private float lettersPerSecond = 45f;
    [SerializeField] private AudioClip lineSound;
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Scripts on the player that get switched off while talking.")]
    [SerializeField] private string[] freezeOnPlayer =
        { "ThirdPersonController", "PlayerSwordAttack", "RockThrower", "HolyWaterThrower" };

    private GameObject player;
    private bool inRange, talking, typing;
    private int index;
    private Coroutine typeRoutine;
    private readonly List<Behaviour> frozen = new List<Behaviour>();

    // UI
    private GameObject canvasObj, box, prompt;
    private Text nameText, bodyText, hintText, promptText;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Awake()
    {
        if (npcRoot == null) npcRoot = transform.parent != null ? transform.parent : transform;
        BuildUI();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        inRange = true;
        player = other.gameObject;
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        inRange = false;
        if (talking) EndDialogue();
    }

    void Update()
    {
        // Paused (pause menu sets timeScale to 0): hide the prompt and ignore keys.
        if (Time.timeScale == 0f)
        {
            prompt.SetActive(false);
            return;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        bool interact = kb != null && kb.eKey.wasPressedThisFrame;

        if (!talking)
        {
            prompt.SetActive(inRange);
            if (inRange && interact) StartDialogue();
            return;
        }

        FacePlayer();

        bool advance = interact
            || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (advance) Next();
    }

    // ---------------- Dialogue flow ----------------
    void StartDialogue()
    {
        if (lines == null || lines.Length == 0 || player == null) return;
        talking = true;
        index = 0;
        prompt.SetActive(false);
        box.SetActive(true);
        nameText.text = speakerName;
        Freeze();
        ShowLine();
    }

    void Next()
    {
        if (typing)
        {
            // First press finishes the line that's typing out
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            bodyText.text = lines[index];
            typing = false;
            return;
        }

        index++;
        if (index >= lines.Length) EndDialogue();
        else ShowLine();
    }

    void ShowLine()
    {
        bool last = index == lines.Length - 1;
        hintText.text = $"{index + 1}/{lines.Length}    E or Click to {(last ? "finish" : "continue")}";
        if (lineSound != null) AudioSource.PlayClipAtPoint(lineSound, npcRoot.position, 0.7f);

        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typeRoutine = StartCoroutine(TypeLine(lines[index]));
    }

    IEnumerator TypeLine(string line)
    {
        if (lettersPerSecond <= 0f)
        {
            bodyText.text = line;
            typing = false;
            yield break;
        }

        typing = true;
        bodyText.text = "";
        float shown = 0f;
        while (shown < line.Length)
        {
            shown += Time.unscaledDeltaTime * lettersPerSecond;
            bodyText.text = line.Substring(0, Mathf.Min(line.Length, Mathf.FloorToInt(shown)));
            yield return null;
        }
        typing = false;
    }

    void EndDialogue()
    {
        if (typeRoutine != null) StopCoroutine(typeRoutine);
        typing = false;
        talking = false;
        box.SetActive(false);
        if (isActiveAndEnabled) StartCoroutine(UnfreezeNextFrame());
        else Unfreeze();
    }

    // ---------------- Player freeze ----------------
    void Freeze()
    {
        frozen.Clear();
        foreach (string scriptName in freezeOnPlayer)
        {
            var b = player.GetComponent(scriptName) as Behaviour;
            if (b != null && b.enabled)
            {
                b.enabled = false;
                frozen.Add(b);
            }
        }

        // Stop the run animation so he doesn't jog on the spot
        Animator anim = player.GetComponent<Animator>();
        if (anim != null)
            foreach (AnimatorControllerParameter p in anim.parameters)
                if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float)
                    anim.SetFloat("Speed", 0f);
    }

    // Wait one frame so the click that closes the dialogue doesn't also swing the sword
    IEnumerator UnfreezeNextFrame()
    {
        yield return null;
        Unfreeze();
    }

    void Unfreeze()
    {
        foreach (Behaviour b in frozen)
            if (b != null) b.enabled = true;
        frozen.Clear();
    }

    void OnDisable()
    {
        if (talking)
        {
            talking = false;
            Unfreeze();
        }
        if (box != null) box.SetActive(false);
        if (prompt != null) prompt.SetActive(false);
    }

    void OnDestroy()
    {
        if (canvasObj != null) Destroy(canvasObj);
    }

    void FacePlayer()
    {
        if (npcRoot == null || player == null) return;
        Vector3 dir = player.transform.position - npcRoot.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        npcRoot.rotation = Quaternion.Slerp(npcRoot.rotation, Quaternion.LookRotation(dir), 6f * Time.deltaTime);
    }

    // ---------------- UI (built in code) ----------------
    void BuildUI()
    {
        canvasObj = new GameObject($"DialogueUI ({speakerName})", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Dialogue box along the bottom of the screen
        box = Panel(canvasObj.transform, "DialogueBox", new Vector2(0.5f, 0f), new Vector2(0f, 40f),
            new Vector2(1100f, 240f), new Color(0.07f, 0.06f, 0.05f, 0.9f));
        nameText = Label(box.transform, "Name", font, 32, FontStyle.Bold, TextAnchor.UpperLeft,
            new Color(0.95f, 0.8f, 0.4f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -60f), new Vector2(-30f, -15f));
        bodyText = Label(box.transform, "Body", font, 28, FontStyle.Normal, TextAnchor.UpperLeft,
            Color.white, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(30f, 50f), new Vector2(-30f, -70f));
        hintText = Label(box.transform, "Hint", font, 20, FontStyle.Italic, TextAnchor.LowerRight,
            new Color(0.75f, 0.75f, 0.75f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 12f), new Vector2(-30f, 45f));
        box.SetActive(false);

        // "Press E to talk" prompt
        prompt = Panel(canvasObj.transform, "TalkPrompt", new Vector2(0.5f, 0.22f), Vector2.zero,
            new Vector2(460f, 56f), new Color(0f, 0f, 0f, 0.6f));
        promptText = Label(prompt.transform, "Text", font, 24, FontStyle.Normal, TextAnchor.MiddleCenter,
            Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        promptText.text = $"Press E to talk to {speakerName}";
        prompt.SetActive(false);
    }

    static GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, anchor.y <= 0f ? 0f : 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    static Text Label(Transform parent, string name, Font font, int size, FontStyle style, TextAnchor align,
        Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.supportRichText = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
