using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PrayerSystem : MonoBehaviour
{
    [Serializable]
    public class PrayerLine
    {
        [TextArea(1, 3)] public string text;
        [Tooltip("Health restored when this line is finished.")]
        public float heal;
        [Tooltip("Demons nearby (tag \"Demon\") are told to flee when this line is finished.")]
        public bool scareDemons;
    }

    [Header("Input")]
    [SerializeField] private Key prayKey = Key.R;

    [Header("Progression")]
    [Tooltip("Off at the start of the game. The town's PrayerUnlockZone turns it on.")]
    [SerializeField] private bool knowsOurFather = false;

    [Header("Praying")]
    [SerializeField] private float secondsPerLine = 2.2f;
    [Tooltip("How fast the knight can be moving before it counts as moving and breaks the prayer.")]
    [SerializeField] private float moveTolerance = 0.3f;
    [SerializeField] private float scareRadius = 8f;

    [Header("Feedback (optional)")]
    [SerializeField] private AudioClip lineSound;
    [SerializeField] private AudioClip amenSound;
    [Tooltip("A glow effect (e.g. from PowerUp Particles) spawned when the prayer is finished.")]
    [SerializeField] private GameObject blessingVFX;

    [Header("The Our Father")]
    [SerializeField] private PrayerLine[] ourFather =
    {
        new PrayerLine { text = "Our Father, who art in heaven, hallowed be thy name;" },
        new PrayerLine { text = "thy kingdom come, thy will be done, on earth as it is in heaven." },
        new PrayerLine { text = "Give us this day our daily bread,", heal = 15f },
        new PrayerLine { text = "and forgive us our trespasses, as we forgive those who trespass against us;", heal = 15f },
        new PrayerLine { text = "and lead us not into temptation,", heal = 15f },
        new PrayerLine { text = "but deliver us from evil. Amen.", scareDemons = true },
    };

    public bool KnowsOurFather => knowsOurFather;
    public bool IsPraying => praying;

    private static readonly Color Gold = new Color(0.95f, 0.8f, 0.4f);

    private PlayerHealth health;
    private CharacterController controller;
    private bool praying;
    private int lineIndex;
    private float lineTimer;

    private string bigTitle, bigBody;
    private float bigUntil;
    private string flash;
    private float flashUntil;

    private GUIStyle titleStyle, bodyStyle, lineStyle, counterStyle, flashStyle;

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        controller = GetComponent<CharacterController>();
    }

    void OnEnable()
    {
        if (health != null) health.Damaged += OnDamaged;
    }

    void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        praying = false;
    }

    public bool UnlockOurFather()
    {
        if (knowsOurFather) return false;
        knowsOurFather = true;
        bigTitle = "You have learned the Our Father";
        bigBody = $"Hold {prayKey} to pray. Stand still and stay safe: moving or getting hit breaks the prayer.";
        bigUntil = Time.time + 6f;
        return true;
    }

    void Update()
    {
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (!praying)
        {
            if (kb[prayKey].wasPressedThisFrame) TryStartPraying();
            return;
        }

        if (!kb[prayKey].isPressed) { Break("Prayer stopped."); return; }
        if (IsMoving()) { Break("Prayer broken: you moved."); return; }

        lineTimer += Time.deltaTime;
        if (lineTimer >= secondsPerLine) CompleteLine();
    }

    void TryStartPraying()
    {
        if (!knowsOurFather) { Flash("You don't know any prayers yet.", 2f); return; }
        if (IsMoving()) { Flash("Stand still to pray.", 1.5f); return; }

        praying = true;
        lineIndex = 0;
        lineTimer = 0f;
    }

    bool IsMoving()
    {
        if (controller == null) return false;
        Vector3 v = controller.velocity;
        v.y = 0f;
        return v.magnitude > moveTolerance;
    }

    void CompleteLine()
    {
        PrayerLine line = ourFather[lineIndex];

        if (line.heal > 0f && health != null)
        {
            health.Heal(line.heal);
            Flash($"+{line.heal:0} health", 1.5f);
        }
        if (line.scareDemons) ScareDemons();
        if (lineSound != null) AudioSource.PlayClipAtPoint(lineSound, transform.position, 0.6f);

        lineIndex++;
        lineTimer = 0f;

        if (lineIndex >= ourFather.Length) FinishPrayer();
    }

    void FinishPrayer()
    {
        praying = false;
        Flash("Amen.", 2f);
        if (amenSound != null) AudioSource.PlayClipAtPoint(amenSound, transform.position, 0.8f);
        if (blessingVFX != null) Destroy(Instantiate(blessingVFX, transform.position, Quaternion.identity), 4f);
    }

    void ScareDemons()
    {
        foreach (Collider hit in Physics.OverlapSphere(transform.position, scareRadius))
            if (hit.CompareTag("Demon"))
                hit.SendMessageUpwards("Flee", transform.position, SendMessageOptions.DontRequireReceiver);
    }

    void OnDamaged(float amount)
    {
        if (praying) Break("Prayer broken: you were hit!");
    }

    void Break(string why)
    {
        praying = false;
        Flash(why, 1.5f);
    }

    void Flash(string msg, float seconds)
    {
        flash = msg;
        flashUntil = Time.time + seconds;
    }

    void OnGUI()
    {
        if (titleStyle == null) BuildStyles();

        float w = Mathf.Min(900f, Screen.width - 40f);
        float x = (Screen.width - w) / 2f;

        if (Time.time < bigUntil)
        {
            Rect r = new Rect(x, Screen.height * 0.18f, w, 110);
            Box(r, 0.7f);
            GUI.Label(new Rect(r.x, r.y + 12, r.width, 40), bigTitle, titleStyle);
            GUI.Label(new Rect(r.x + 20, r.y + 55, r.width - 40, 50), bigBody, bodyStyle);
        }

        if (praying)
        {
            Rect r = new Rect(x, Screen.height * 0.70f, w, 100);
            Box(r, 0.6f);
            GUI.Label(new Rect(r.x + 20, r.y + 10, r.width - 40, 60), ourFather[lineIndex].text, lineStyle);

            Rect bar = new Rect(r.x + 40, r.y + 75, r.width - 80, 8);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = Gold;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * (lineTimer / secondsPerLine), bar.height), Texture2D.whiteTexture);
            GUI.color = old;

            GUI.Label(new Rect(r.x, r.y + r.height + 4, r.width, 24), $"{lineIndex + 1}/{ourFather.Length}", counterStyle);
        }

        if (Time.time < flashUntil && !string.IsNullOrEmpty(flash))
            GUI.Label(new Rect(x, Screen.height * 0.62f, w, 30), flash, flashStyle);
    }

    void BuildStyles()
    {
        titleStyle = Style(30, FontStyle.Bold, Gold);
        bodyStyle = Style(20, FontStyle.Normal, Color.white);
        lineStyle = Style(24, FontStyle.Italic, Color.white);
        counterStyle = Style(16, FontStyle.Normal, new Color(1f, 1f, 1f, 0.7f));
        flashStyle = Style(20, FontStyle.Bold, Color.white);
    }

    static GUIStyle Style(int size, FontStyle fontStyle, Color color)
    {
        var s = new GUIStyle(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = fontStyle,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true
        };
        s.normal.textColor = color;
        return s;
    }

    static void Box(Rect r, float alpha)
    {
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, alpha);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }
}
