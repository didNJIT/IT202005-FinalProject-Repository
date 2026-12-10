using UnityEngine;
using UnityEngine.InputSystem;
 
// Task 5: Raycasts from the camera on RIGHT click and spawns a prefab where the ray
// hits something on the chosen layer(s). Anything not in the LayerMask is ignored
// (including the player's own capsule).
//
// The spawned object is lifted automatically so its bottom sits on the surface,
// whatever its size (a 1-unit sphere, a 2.3-unit rock, a scaled-down rock, etc.).
public class RaycastSpawner : MonoBehaviour
{
    [SerializeField] private GameObject prefab;
    [SerializeField] private LayerMask groundMask;     // tick only the "Ground" layer
    [SerializeField] private float maxDistance = 100f;
    [SerializeField] private float surfaceOffset = 0.05f; // small extra gap above the surface
    [SerializeField] private bool alignToSlope = true;    // tilt the object to match the ground
    [SerializeField] private Camera cam;                // leave empty to use Camera.main
    [SerializeField] private float lifetime = 5f;       // seconds before it despawns (0 = never)
 
    void Awake()
    {
        if (cam == null) cam = Camera.main;
    }
 
    void Update()
    {
        if (Mouse.current == null || !Mouse.current.rightButton.wasPressedThisFrame) return;
 
        Vector2 screenPos = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : Mouse.current.position.ReadValue();
 
        Ray ray = cam.ScreenPointToRay(screenPos);
 
        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, groundMask))
        {
            Quaternion spawnRot = alignToSlope
                ? Quaternion.FromToRotation(Vector3.up, hit.normal)   // align to slope
                : Quaternion.identity;
 
            // Spawn at the hit point first, then measure the object and lift it
            GameObject spawned = Instantiate(prefab, hit.point, spawnRot);
            PlaceOnSurface(spawned, hit.point);
 
            if (lifetime > 0f) Destroy(spawned, lifetime);
        }
 
        Debug.DrawRay(ray.origin, ray.direction * maxDistance, Color.red, 1f);
    }
 
    // Moves the object up so the lowest point of its mesh sits just above the hit point.
    // Works for any size or pivot position.
    void PlaceOnSurface(GameObject obj, Vector3 surfacePoint)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            // Nothing to measure: fall back to a simple lift
            obj.transform.position = surfacePoint + Vector3.up * 0.5f;
            return;
        }
 
        // Combine the bounds of every visible part (handles LOD groups and multi-part prefabs)
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
 
        // How far the bottom of the object is below the surface point
        float sinkDepth = surfacePoint.y - bounds.min.y;
 
        obj.transform.position += Vector3.up * (sinkDepth + surfaceOffset);
 
        // Physics objects should start from a clean position
        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb != null) Physics.SyncTransforms();
    }
}
 