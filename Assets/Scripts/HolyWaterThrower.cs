using UnityEngine;
using UnityEngine.InputSystem;

public class HolyWaterThrower : MonoBehaviour, IHolyWaterReceiver
{
    [Header("Input")]
    [SerializeField] private Key throwKey = Key.Q;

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
    [SerializeField] private float throwSpeed = 16f;
    [SerializeField] private float upwardBoost = 4f;
    [SerializeField] private float spawnForwardOffset = 0.8f;
    [SerializeField] private float spinAmount = 8f;

    [Header("Ammo & cooldown")]
    [SerializeField] private int maxFlasks = 3;
    [SerializeField] private int startingFlasks = 3;
    [SerializeField] private float cooldown = 1.5f;

    [Header("On-screen count")]
    [SerializeField] private bool showDebugCount = true;

    public int Flasks { get; private set; }
    public int MaxFlasks => maxFlasks;

    private float nextThrowTime;
    private GUIStyle countStyle;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        Flasks = Mathf.Clamp(startingFlasks, 0, maxFlasks);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;
        if (keyboard[throwKey].wasPressedThisFrame) TryThrow();
    }

    void TryThrow()
    {
        if (Time.time < nextThrowTime || Flasks <= 0) return;
        if (flaskPrefab == null || throwPoint == null || cam == null)
        {
            Debug.LogWarning("HolyWaterThrower: assign Flask Prefab, Throw Point and Camera in the Inspector.");
            return;
        }

        Flasks--;
        nextThrowTime = Time.time + cooldown;

        Vector3 aimPoint = FindAimPoint();
        Vector3 toAim = (aimPoint - throwPoint.position).normalized;
        Vector3 spawnPos = throwPoint.position + toAim * spawnForwardOffset;
        Vector3 direction = (aimPoint - spawnPos).normalized;

        Rigidbody flask = Instantiate(flaskPrefab, spawnPos, Quaternion.LookRotation(direction));

        if (ownerCollider != null)
            foreach (Collider c in flask.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(c, ownerCollider);

        flask.AddForce(direction * throwSpeed + Vector3.up * upwardBoost, ForceMode.VelocityChange);
        flask.AddTorque(Random.insideUnitSphere * spinAmount, ForceMode.VelocityChange);
    }

    Vector3 FindAimPoint()
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float skip = Vector3.Distance(cam.transform.position, throwPoint.position);
        Vector3 rayStart = ray.origin + ray.direction * skip;

        return Physics.Raycast(rayStart, ray.direction, out RaycastHit hit, maxAimDistance, aimMask, QueryTriggerInteraction.Ignore)
            ? hit.point
            : rayStart + ray.direction * maxAimDistance;
    }

    public void Refill() => Flasks = maxFlasks;

    public bool TryAddHolyWater(int amount)
    {
        if (Flasks >= maxFlasks) return false;
        Flasks = Mathf.Min(Flasks + amount, maxFlasks);
        return true;
    }

    void OnGUI()
    {
        if (!showDebugCount) return;

        if (countStyle == null)
        {
            countStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            countStyle.normal.textColor = Color.white;
        }

        HudScale.Begin();
        string cd = Time.time < nextThrowTime ? $"  (cooldown {nextThrowTime - Time.time:0.0}s)" : "";
        GUI.Label(new Rect(20, 20, 400, 30), $"Holy Water: {Flasks}/{maxFlasks}{cd}", countStyle);
        HudScale.End();
    }
}