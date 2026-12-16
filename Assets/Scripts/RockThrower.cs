using UnityEngine;
using UnityEngine.InputSystem;

public class RockThrower : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private Key throwKey = Key.F;

    [Header("Rock")]
    [SerializeField] private GameObject rockPrefab;
    [SerializeField] private float rockScale = 0.4f;
    [Tooltip("Seconds before a thrown rock is removed.")]
    [SerializeField] private float lifetime = 8f;

    [Header("Throw")]
    [SerializeField] private float throwSpeed = 20f;
    [Tooltip("Extra lift so the rock arcs.")]
    [SerializeField] private float upwardArc = 0.15f;
    [SerializeField] private float spinAmount = 5f;
    [Tooltip("Seconds between throws.")]
    [SerializeField] private float cooldown = 0.4f;
    [Tooltip("Where the rock appears, relative to the knight: X = right, Y = up, Z = forward.")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 1.6f, 1.2f);

    [Header("References")]
    [Tooltip("Leave empty to use the main camera.")]
    [SerializeField] private Camera cam;

    private float nextThrowTime;
    private Collider playerCollider;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        playerCollider = GetComponent<Collider>();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || Time.time < nextThrowTime) return;
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;
        if (!keyboard[throwKey].wasPressedThisFrame) return;

        Throw();
        nextThrowTime = Time.time + cooldown;
    }

    void Throw()
    {
        if (rockPrefab == null || cam == null)
        {
            Debug.LogWarning("RockThrower: assign the Rock Prefab (and a camera) in the Inspector.");
            return;
        }

        Vector3 spawnPos = transform.position
                         + transform.right * spawnOffset.x
                         + Vector3.up * spawnOffset.y
                         + transform.forward * spawnOffset.z;

        GameObject rock = Instantiate(rockPrefab, spawnPos, Random.rotation);
        rock.transform.localScale *= rockScale;
        Destroy(rock, lifetime);

        if (playerCollider != null)
            foreach (Collider c in rock.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(c, playerCollider);

        Rigidbody rb = rock.GetComponent<Rigidbody>();
        if (rb == null)
        {
            Debug.LogWarning("RockThrower: the rock prefab has no Rigidbody, so it can't be thrown.");
            return;
        }

        Vector3 dir = (cam.transform.forward + Vector3.up * upwardArc).normalized;
        rb.AddForce(dir * throwSpeed, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * spinAmount, ForceMode.VelocityChange);
    }
}