using UnityEngine;
using UnityEngine.InputSystem;

// Attach to PlayerArmature. Left-click throws a rock where the camera is aiming.
// The rock prefab needs a Rigidbody and a Mesh Collider with Convex checked.
public class RockThrower : MonoBehaviour
{
    [Header("Rock")]
    public GameObject rockPrefab;          // e.g. Rock_blank_colored
    public float rockScale = 0.4f;         // shrink the rock so it's throwable
    public float lifetime = 8f;            // seconds before the rock is removed

    [Header("Throw")]
    public float throwSpeed = 20f;         // how hard it's thrown
    public float upwardArc = 0.15f;        // adds a little lift so it arcs
    public float cooldown = 0.4f;          // seconds between throws
    public Vector3 spawnOffset = new Vector3(0f, 1.6f, 1.2f); // up and in front of player

    [Header("References")]
    public Camera cam;                     // drag MainCamera here (auto-found if empty)

    private float nextThrowTime;
    private Collider playerCollider;

    void Start()
    {
        if (cam == null) cam = Camera.main;
        playerCollider = GetComponent<Collider>();   // the CharacterController counts as a collider
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.fKey.wasPressedThisFrame && Time.time >= nextThrowTime)
        {
            Throw();
            nextThrowTime = Time.time + cooldown;
        }
    }

    void Throw()
    {
        // Spawn just in front of the player at chest height
        Vector3 spawnPos = transform.position
                         + Vector3.up * spawnOffset.y
                         + transform.forward * spawnOffset.z;

        GameObject rock = Instantiate(rockPrefab, spawnPos, Random.rotation);
        rock.transform.localScale *= rockScale;

        // Don't let the rock bump into the player who threw it
        if (playerCollider != null)
        {
            foreach (Collider c in rock.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(c, playerCollider);
        }

        Rigidbody rb = rock.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Throw where the camera is looking, with a slight upward arc
            Vector3 dir = (cam.transform.forward + Vector3.up * upwardArc).normalized;
            rb.AddForce(dir * throwSpeed, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 5f, ForceMode.VelocityChange); // tumble
        }
        else
        {
            Debug.LogWarning("RockThrower: the rock prefab has no Rigidbody, so it can't be thrown.");
        }

        Destroy(rock, lifetime);
    }
}
