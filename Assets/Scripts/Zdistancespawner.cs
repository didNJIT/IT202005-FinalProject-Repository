
using UnityEngine;
using UnityEngine.InputSystem;
 
// Task 4: Spawns a prefab at a FIXED distance in front of the camera on LEFT click.
// Attach to an empty GameObject (e.g. "Spawners"), assign the prefab in the Inspector.
public class ZDistanceSpawner : MonoBehaviour
{
    [SerializeField] private GameObject prefab;
    [SerializeField] private float zDistance = 5f;   // how far in front of the camera to spawn
    [SerializeField] private Camera cam;             // leave empty to use Camera.main
    [SerializeField] private float lifetime = 5f;    // seconds before it despawns (0 = never)
 
    void Awake()
    {
        if (cam == null) cam = Camera.main;
    }
 
    void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
 
        // First-person controllers lock the cursor, so aim from the screen centre (the crosshair).
        Vector2 screenPos = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : Mouse.current.position.ReadValue();
 
        // The Z value of ScreenToWorldPoint is the distance from the camera.
        Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDistance));
        GameObject spawned = Instantiate(prefab, worldPos, Quaternion.identity);
        if (lifetime > 0f) Destroy(spawned, lifetime);
    }
}
 