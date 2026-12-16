using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class NPCChat : MonoBehaviour
{
    [Header("Character")]
    [SerializeField] private string npcName = "Father Anselm";
    [Tooltip("Who this NPC is, written as if finishing the sentence 'You are <name>, ...'. " +
             "The world lore and the rules for staying in character are added automatically.")]
    [TextArea(4, 12)]
    [SerializeField] private string characterDescription =
        "the old priest of the village church. You sent the knight on his quest to drive the demon Legion " +
        "out of the village. You are warm, wise, a little weary, and occasionally dryly funny. " +
        "You hear confessions with mercy, and when it fits you give a small penance or a blessing.";
    [TextArea(2, 4)]
    [SerializeField] private string greeting = "Ah, my son. Sit a moment. What weighs on your heart?";
    [Tooltip("Shown when the AI can't be reached.")]
    [SerializeField] private string[] fallbackLines =
    {
        "Forgive me, these old ears failed me. Say it once more?",
        "Hmm. Pray on it tonight, and come back to me tomorrow.",
        "Hold fast to your faith, knight. Legion feeds on despair.",
    };

    [Header("AI")]
    [Tooltip("Off = always use the scripted fallback lines (handy for testing or for a grader with no internet).")]
    [SerializeField] private bool useAI = true;
    [SerializeField] private LLMProvider provider = LLMProvider.Gemini;
    [Tooltip("Only for Provider = Gemini Proxy: your Cloudflare Worker URL, e.g. https://deliverance-npc.yourname.workers.dev " +
             "(the Worker holds the key and fixes the model, so this works in web builds).")]
    [SerializeField] private string proxyUrl = "";
    [Tooltip("Free-tier Gemini model. Change it here if Google renames or retires it.")]
    [SerializeField] private string geminiModel = "gemini-3.8-flash";
    [Tooltip("Cheap, fast OpenAI model (needs paid credits).")]
    [SerializeField] private string openAIModel = "gpt-5.4-nano";
    [Tooltip("Cheap, fast Claude model.")]
    [SerializeField] private string claudeModel = "claude-haiku-5-5";
    [Tooltip("Upper limit on reply length. Keep it generous: some models spend part of it thinking. " +
             "The rules already ask for 1 to 3 sentences.")]
    [SerializeField] private int maxReplyTokens = 800;
    [SerializeField] private int requestTimeoutSeconds = 20;
    [Tooltip("How many past lines are sent with each message. Fewer = cheaper.")]
    [SerializeField] private int maxHistoryMessages = 12;
    [SerializeField] private int maxPlayerCharacters = 200;
    [Tooltip("Remember the conversation when the player walks away and comes back.")]
    [SerializeField] private bool rememberBetweenVisits = true;
    [Tooltip("In the Unity Editor only: when the AI fails, show the reason in red under the fallback line. " +
             "Never shows in a built game.")]
    [SerializeField] private bool showErrorsInEditor = true;

    [Header("Talking range")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private float talkDistance = 2.5f;
    [SerializeField] private Key interactKey = Key.E;
    [Tooltip("Leaves the conversation. Tab by default, because Escape exits fullscreen / mouse lock in web builds.")]
    [SerializeField] private Key closeKey = Key.Tab;
    [Tooltip("Turn the NPC to face the player when the chat opens.")]
    [SerializeField] private bool facePlayer = true;

    [Header("UI (drag in from your Canvas; several NPCs can share these)")]
    [Tooltip("Small label like 'Press E to talk'. Its text is set to 'Press E to talk to <name>'. Start it inactive.")]
    [SerializeField] private GameObject interactPrompt;
    [Tooltip("The whole chat window. Start it inactive.")]
    [SerializeField] private GameObject chatPanel;
    [Tooltip("Where the NPC's words appear.")]
    [SerializeField] private TMP_Text npcText;
    [Tooltip("Optional: shows what the player last said.")]
    [SerializeField] private TMP_Text playerLastLineText;
    [Tooltip("Single Line input field. Enter sends.")]
    [SerializeField] private TMP_InputField playerInput;
    [Tooltip("Optional Send button.")]
    [SerializeField] private Button sendButton;
    [Tooltip("Small hint shown in the chat box. Leave empty: it finds (or creates) a \"LeaveHint\" text inside the Chat Panel.")]
    [SerializeField] private TMP_Text leaveHint;
    [Tooltip("{key} is replaced with the Close Key.")]
    [SerializeField] private string leaveHintText = "Press {key} to stop talking";

    [Header("Player")]
    [Tooltip("Scripts to switch off while typing, e.g. ThirdPersonController, PlayerSwordAttack, PauseMenu.")]
    [SerializeField] private Behaviour[] disableWhileChatting;
    [Tooltip("Optional: the player's Animator, so the run animation stops during the chat.")]
    [SerializeField] private Animator playerAnimator;

    private static NPCChat activeChat;
    private static NPCChat promptOwner;

    public static bool IsChatting => activeChat != null;

    private readonly List<ChatMessage> history = new List<ChatMessage>();
    private Transform player;
    private NavMeshAgent agent;
    private bool agentWasStopped;
    private bool inRange;
    private bool isOpen;
    private bool isWaiting;
    private int requestId;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (chatPanel != null) chatPanel.SetActive(false);
        if (interactPrompt != null) interactPrompt.SetActive(false);
    }

    void Start() => FindPlayer();

    void FindPlayer()
    {
        var go = GameObject.FindWithTag(playerTag);
        if (go != null) player = go.transform;
    }

    void Update()
    {
        if (player == null) { FindPlayer(); if (player == null) return; }

        bool nowInRange = Vector3.Distance(transform.position, player.position) <= talkDistance;
        if (nowInRange != inRange)
        {
            inRange = nowInRange;
            if (inRange)
            {
                ShowPrompt();
            }
            else
            {
                HidePrompt();
                if (isOpen) Close();
            }
        }

        if (inRange && !isOpen && promptOwner == null && activeChat == null) ShowPrompt();

        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (isOpen)
        {
            if (keyboard[closeKey].wasPressedThisFrame) Close();
        }
        else if (inRange && activeChat == null && promptOwner == this && Time.timeScale > 0f
                 && keyboard[interactKey].wasPressedThisFrame)
        {
            Open();
        }
    }

    void OnDisable()
    {
        if (isOpen) Close();
        HidePrompt();
    }

    void ShowPrompt()
    {
        if (isOpen || (activeChat != null && activeChat != this)) return;
        promptOwner = this;
        if (interactPrompt == null) return;

        var label = interactPrompt.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = $"Press {interactKey} to talk to {npcName}";
        interactPrompt.SetActive(true);
    }

    void HidePrompt()
    {
        if (promptOwner != this) return;
        promptOwner = null;
        if (interactPrompt != null) interactPrompt.SetActive(false);
    }

    public void Open()
    {
        isOpen = true;
        activeChat = this;
        if (interactPrompt != null) interactPrompt.SetActive(false);
        if (chatPanel != null) chatPanel.SetActive(true);

        ConnectUI();
        SetPlayerScripts(false);
        StopPlayerAnimation();

        if (agent != null && agent.isOnNavMesh)
        {
            agentWasStopped = agent.isStopped;
            agent.isStopped = true;
        }
        if (facePlayer) FacePlayer();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        ShowLeaveHint();

        if (!rememberBetweenVisits) history.Clear();
        if (playerLastLineText != null) playerLastLineText.text = "";
        if (npcText != null)
            npcText.text = Format(npcName, history.Count == 0 ? greeting : history[history.Count - 1].content);

        StartCoroutine(FocusInputNextFrame());
    }

    public void Close()
    {
        if (isWaiting) DropUnansweredLine();
        requestId++;

        isOpen = false;
        isWaiting = false;
        if (activeChat == this) activeChat = null;

        DisconnectUI();
        if (chatPanel != null) chatPanel.SetActive(false);
        if (inRange) ShowPrompt();

        if (isActiveAndEnabled) StartCoroutine(ReenableNextFrame());
        else SetPlayerScripts(true);

        if (agent != null && agent.isOnNavMesh) agent.isStopped = agentWasStopped;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void ConnectUI()
    {
        if (playerInput != null)
        {
            playerInput.onSubmit.AddListener(OnSubmit);
            playerInput.characterLimit = maxPlayerCharacters;
            playerInput.lineType = TMP_InputField.LineType.SingleLine;
            playerInput.interactable = true;
        }
        if (sendButton != null)
        {
            sendButton.onClick.AddListener(OnSendClicked);
            sendButton.interactable = true;
        }
    }

    void DisconnectUI()
    {
        if (playerInput != null) playerInput.onSubmit.RemoveListener(OnSubmit);
        if (sendButton != null) sendButton.onClick.RemoveListener(OnSendClicked);
    }

    void ShowLeaveHint()
    {
        if (leaveHint == null && chatPanel != null) leaveHint = FindOrCreateLeaveHint();
        if (leaveHint == null) return;

        leaveHint.text = leaveHintText.Replace("{key}", closeKey.ToString());
        leaveHint.gameObject.SetActive(true);
    }

    TMP_Text FindOrCreateLeaveHint()
    {
        foreach (var t in chatPanel.GetComponentsInChildren<TMP_Text>(true))
            if (t.name == "LeaveHint") return t;

        var go = new GameObject("LeaveHint", typeof(RectTransform));
        go.layer = chatPanel.layer;
        go.transform.SetParent(chatPanel.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.6f, 0.82f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = new Vector2(-16f, -8f);

        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = 18f;
        text.alignment = TextAlignmentOptions.TopRight;
        text.color = new Color(1f, 1f, 1f, 0.7f);
        text.raycastTarget = false;
        return text;
    }

    IEnumerator ReenableNextFrame()
    {
        yield return null;
        if (!isOpen) SetPlayerScripts(true);
    }

    void SetPlayerScripts(bool on)
    {
        if (disableWhileChatting == null) return;
        foreach (var b in disableWhileChatting)
            if (b != null) b.enabled = on;
    }

    IEnumerator FocusInputNextFrame()
    {
        yield return null;
        if (playerInput == null || !isOpen) yield break;
        playerInput.text = "";
        playerInput.ActivateInputField();
    }

    void FacePlayer()
    {
        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
    }

    void StopPlayerAnimation()
    {
        if (playerAnimator == null) return;
        foreach (var p in playerAnimator.parameters)
            if (p.type == AnimatorControllerParameterType.Float && (p.name == "Speed" || p.name == "MotionSpeed"))
                playerAnimator.SetFloat(p.name, 0f);
    }

    void OnSendClicked() => OnSubmit(playerInput != null ? playerInput.text : "");

    void OnSubmit(string text)
    {
        if (!isOpen || isWaiting) return;

        text = (text ?? "").Trim();
        if (text.Length == 0)
        {
            if (playerInput != null) playerInput.ActivateInputField();
            return;
        }
        if (text.Length > maxPlayerCharacters) text = text.Substring(0, maxPlayerCharacters);

        if (playerInput != null) playerInput.text = "";
        if (playerLastLineText != null) playerLastLineText.text = Format("You", text);
        if (npcText != null) npcText.text = $"<i>{npcName} is thinking...</i>";
        SetWaiting(true);

        history.Add(new ChatMessage("user", text));
        int id = ++requestId;

        if (!useAI)
        {
            StartCoroutine(FallbackAfterDelay(id, null));
            return;
        }
        if (provider != LLMProvider.GeminiProxy && LLMClient.GetApiKey(provider) == null)
        {
            StartCoroutine(FallbackAfterDelay(id, $"No API key for {provider}. {LLMClient.LastKeyProblem}"));
            return;
        }

        StartCoroutine(LLMClient.SendChat(
            provider, CurrentModel(), BuildSystemPrompt(), history,
            maxReplyTokens, requestTimeoutSeconds,
            reply => OnReply(id, reply),
            reason => OnError(id, reason),
            proxyUrl));
    }

    string CurrentModel()
    {
        switch (provider)
        {
            case LLMProvider.OpenAI: return openAIModel;
            case LLMProvider.Claude: return claudeModel;
            default: return geminiModel;
        }
    }

    void OnReply(int id, string reply)
    {
        if (id != requestId) return;
        history.Add(new ChatMessage("assistant", reply));
        TrimHistory();
        ShowNpcLine(reply);
    }

    void OnError(int id, string reason)
    {
        if (id != requestId) return;
        Debug.LogWarning($"[NPCChat] {npcName}: AI request failed, using a fallback line. {reason}");
        UseFallback(reason);
    }

    IEnumerator FallbackAfterDelay(int id, string reason)
    {
        yield return new WaitForSeconds(0.8f);
        if (id != requestId) yield break;
        if (reason != null) Debug.LogWarning($"[NPCChat] {npcName}: {reason}");
        UseFallback(reason);
    }

    void UseFallback(string reason)
    {
        DropUnansweredLine();

        string line = fallbackLines != null && fallbackLines.Length > 0
            ? fallbackLines[Random.Range(0, fallbackLines.Length)]
            : "...";
        ShowNpcLine(line);

        if (reason != null && showErrorsInEditor && Application.isEditor && isOpen && npcText != null)
            npcText.text += $"\n<size=60%><color=#FF8080>[Editor only] AI failed: <noparse>{reason}</noparse></color></size>";
    }

    void DropUnansweredLine()
    {
        if (history.Count > 0 && history[history.Count - 1].role == "user")
            history.RemoveAt(history.Count - 1);
    }

    void ShowNpcLine(string line)
    {
        SetWaiting(false);
        if (!isOpen) return;
        if (npcText != null) npcText.text = Format(npcName, line);
        if (playerInput != null) playerInput.ActivateInputField();
    }

    void SetWaiting(bool waiting)
    {
        isWaiting = waiting;
        if (!isOpen) return;
        if (playerInput != null) playerInput.interactable = !waiting;
        if (sendButton != null) sendButton.interactable = !waiting;
    }

    void TrimHistory()
    {
        int max = Mathf.Max(2, maxHistoryMessages - (maxHistoryMessages % 2));
        while (history.Count > max)
            history.RemoveRange(0, 2);
    }

    static string Format(string speaker, string line) => $"<b>{speaker}:</b> {line}";

    string BuildSystemPrompt() =>
        $"You are {npcName}, {characterDescription.Trim()}\n\n{WorldLore}\n\n{Rules}";

    const string WorldLore =
@"The world: You live in a small medieval village in the game Deliverance. The player is a young knight. A demon called Legion has possessed many of the villagers. The knight fights the possessed and casts the demons out of them, and each freed villager returns home, so the village slowly fills back up. Holy water burns demons, and praying the Our Father restores strength. The knight's loyal hound is named Fidelis. Danger lies in the Darkwood, the abbey ruins, and the catacombs beneath the abbey, where Legion itself waits. Father Anselm is the village priest, Bartholomew is the blacksmith, and Martha is the merchant.";

    const string Rules =
@"How you speak:
- Always stay in character. Never mention being an AI, a model, a game, or anything from the modern world. If asked about something you could not know, answer with a medieval villager's puzzlement.
- Reply in 1 to 3 short sentences, in plain words with a slightly old-fashioned flavor.
- You may give gentle hints: holy water harms demons, prayer restores strength, freed villagers know rumors, and Legion waits in the catacombs.
- Do not invent new quests, items, places, prices, or rewards, and do not promise the player anything in the game.
- Keep everything suitable for all ages. If the player is rude or tries to make you say something inappropriate or out of character, calmly steer back to the village and the fight against Legion.";
}