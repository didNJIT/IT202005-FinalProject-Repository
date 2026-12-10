using UnityEngine;
using UnityEngine.InputSystem;

// Put this on PlayerArmature (next to RockThrower).
// Press G to throw a Holy Water Flask toward the crosshair.
// Limited flasks + a cooldown. Refill at the church font (HolyFont.cs) or, later, Martha's shop.
public class HolyWaterThrower : MonoBehaviour, IHolyWaterReceiver
{
    [Header("Prefab & aiming")]
    [Tooltip("The HolyWaterFlask prefab (needs a Rigidbody + HolyWaterFlask script).")]
    [SerializeField] private Rigidbody flaskPrefab;
    [Tooltip("Where the flask spawns from. PlayerCameraRoot works well (shoulder height).")]
    [SerializeField] private Transform throwPoint;
    [Tooltip("The player's own collider, so the flask doesn't shatter on the knight.")]
    [SerializeField] private Collider ownerCollider;
    [SerializeField] private Camera cam;
    [Tooltip("Layers the crosshair can aim at. Leave as Everything to start.")]
    [SerializeField] private LayerMask aimMask = ~0;
    [SerializeField] private float maxAimDistance = 60f;

    [Header("Throw feel")]
    [SerializeField] private float throwSpeed = 16f;   // a bit slower than the rock: it's glass, it lobs
    [SerializeField] private float upwardBoost = 4f;   // more arc than the rock
    [SerializeField] private float spawnForwardOffset = 0.8f;
    [SerializeField] private float spinAmount = 8f;    // tumbles in the air, looks nice

    [Header("Ammo & cooldown")]
    [SerializeField] private int maxFlasks = 3;
    [SerializeField] private int startingFlasks = 3;
    [SerializeField] private float cooldown = 1.5f;

    [Header("Temporary on-screen count (replace with HUD later)")]
    [SerializeField] private bool showDebugCount = true;

    public int Flasks { get; private set; }
    public int MaxFlasks => maxFlasks;
    private float nextThrowTime;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        Flasks = Mathf.Clamp(startingFlasks, 0, maxFlasks);
    }

    void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current.qKey.wasPressedThisFrame) TryThrow();
    }

    public void TryThrow()
    {
        if (Time.time < nextThrowTime) return;
        if (Flasks <= 0) return;   // later: play an "empty" click sound
        if (flaskPrefab == null || throwPoint == null || cam == null)
        {
            Debug.LogWarning("HolyWaterThrower: assign Flask Prefab, Throw Point and Camera in the Inspector.");
            return;
        }

        Flasks--;
        nextThrowTime = Time.time + cooldown;

        // 1. Find what the crosshair (screen centre) points at.
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float skip = Vector3.Distance(cam.transform.position, throwPoint.position);
        Vector3 rayStart = ray.origin + ray.direction * skip;

        Vector3 aimPoint = Physics.Raycast(rayStart, ray.direction, out RaycastHit hit, maxAimDistance, aimMask, QueryTriggerInteraction.Ignore)
            ? hit.point
            : rayStart + ray.direction * maxAimDistance;

        // 2. Spawn just in front of the throw point.
        Vector3 toAim = (aimPoint - throwPoint.position).normalized;
        Vector3 spawnPos = throwPoint.position + toAim * spawnForwardOffset;
        Vector3 direction = (aimPoint - spawnPos).normalized;

        Rigidbody flask = Instantiate(flaskPrefab, spawnPos, Quaternion.LookRotation(direction));

        // 3. Ignore the thrower.
        if (ownerCollider != null)
            foreach (Collider c in flask.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(c, ownerCollider);

        // 4. Launch with a lob and a tumble.
        flask.AddForce(direction * throwSpeed + Vector3.up * upwardBoost, ForceMode.VelocityChange);
        flask.AddTorque(Random.insideUnitSphere * spinAmount, ForceMode.VelocityChange);
    }

    // Called by HolyFont (church) now, and by the Merchant shop later.
    public void Refill() => Flasks = maxFlasks;
    public bool AddFlasks(int amount)
    {
        if (Flasks >= maxFlasks) return false;
        Flasks = Mathf.Min(Flasks + amount, maxFlasks);
        return true;
    }

    // Called by Fidelis when you pet him (see FidelisCompanion / IHolyWaterReceiver).
    public bool TryAddHolyWater(int amount) => AddFlasks(amount);

    void OnGUI()
    {
        if (!showDebugCount) return;
        HudScale.Begin();   // keeps the counter the same size in the Editor and the web build
        string cd = Time.time < nextThrowTime ? $"  (cooldown {nextThrowTime - Time.time:0.0}s)" : "";
        var style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(20, 20, 400, 30), $"Holy Water: {Flasks}/{maxFlasks}{cd}", style);
        HudScale.End();
    }
}
