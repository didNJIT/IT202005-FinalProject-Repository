using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on PlayerArmature (next to PlayerHealth).
// The knight starts knowing no prayers. A PrayerUnlockZone at the edge of town teaches him the Our Father.
// Then: hold F while standing still to recite it line by line. Each finished petition gives its blessing.
// Letting go of F, moving, or getting hit breaks the prayer, so pick a safe moment.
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

    private PlayerHealth health;
    private CharacterController controller;
    private bool praying;
    private int lineIndex;
    private float lineTimer;

    private string bigTitle, bigBody;
    private float bigUntil;
    private string flash;
    private float flashUntil;
    private Texture2D white;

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

    // Called by PrayerUnlockZone. Returns true the first time only.
    public bool UnlockOurFather()
    {
        if (knowsOurFather) return false;
        knowsOurFather = true;
        bigTitle = "You have learned the Our Father";
        bigBody = "Hold F to pray. Stand still and stay safe: moving or getting hit breaks the prayer.";
        bigUntil = Time.time + 6f;
        return true;
    }

    void Update()
    {
        if (Time.timeScale == 0f) return;   // paused
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (!praying)
        {
            if (!kb.rKey.wasPressedThisFrame) return;
            if (!knowsOurFather) { Flash("You don't know any prayers yet.", 2f); return; }
            if (IsMoving()) { Flash("Stand still to pray.", 1.5f); return; }
            praying = true;
            lineIndex = 0;
            lineTimer = 0f;
            return;
        }

        if (!kb.rKey.isPressed) { Break("Prayer stopped."); return; }
        if (IsMoving()) { Break("Prayer broken: you moved."); return; }

        lineTimer += Time.deltaTime;
        if (lineTimer >= secondsPerLine) CompleteLine();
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

        if (lineIndex >= ourFather.Length)
        {
            praying = false;
            Flash("Amen.", 2f);
            if (amenSound != null) AudioSource.PlayClipAtPoint(amenSound, transform.position, 0.8f);
            if (blessingVFX != null) Destroy(Instantiate(blessingVFX, transform.position, Quaternion.identity), 4f);
        }
    }

    void ScareDemons()
    {
        // Each demon script can have a  void Flee(Vector3 fromPosition)  method; this calls it.
        foreach (Collider hit in Physics.OverlapSphere(transform.position, scareRadius))
            if (hit.gameObject.tag == "Demon")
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

    // ---------------- On-screen text ----------------
    void OnGUI()
    {
        if (white == null) white = Texture2D.whiteTexture;
        float w = Mathf.Min(900f, Screen.width - 40f);
        float x = (Screen.width - w) / 2f;

        // "You have learned..." announcement
        if (Time.time < bigUntil)
        {
            var title = Style(30, FontStyle.Bold, new Color(0.95f, 0.8f, 0.4f));
            var body = Style(20, FontStyle.Normal, Color.white);
            Rect r = new Rect(x, Screen.height * 0.18f, w, 110);
            Box(r, 0.7f);
            GUI.Label(new Rect(r.x, r.y + 12, r.width, 40), bigTitle, title);
            GUI.Label(new Rect(r.x + 20, r.y + 55, r.width - 40, 50), bigBody, body);
        }

        // The prayer line being recited, with a progress bar
        if (praying)
        {
            Rect r = new Rect(x, Screen.height * 0.70f, w, 100);
            Box(r, 0.6f);
            GUI.Label(new Rect(r.x + 20, r.y + 10, r.width - 40, 60), ourFather[lineIndex].text,
                Style(24, FontStyle.Italic, Color.white));

            Rect bar = new Rect(r.x + 40, r.y + 75, r.width - 80, 8);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.2f);
            GUI.DrawTexture(bar, white);
            GUI.color = new Color(0.95f, 0.8f, 0.4f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * (lineTimer / secondsPerLine), bar.height), white);
            GUI.color = old;

            GUI.Label(new Rect(r.x, r.y + r.height + 4, r.width, 24),
                $"{lineIndex + 1}/{ourFather.Length}", Style(16, FontStyle.Normal, new Color(1f, 1f, 1f, 0.7f)));
        }

        // Small messages ("+15 health", "Prayer broken", ...)
        if (Time.time < flashUntil && !string.IsNullOrEmpty(flash))
            GUI.Label(new Rect(x, Screen.height * 0.62f, w, 30), flash, Style(20, FontStyle.Bold, Color.white));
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

    void Box(Rect r, float alpha)
    {
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, alpha);
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }
}
