using UnityEngine;
using UnityEngine.InputSystem;

public class ZDistanceSpawner : MonoBehaviour
{
    [SerializeField] private GameObject prefab;
    [Tooltip("How far in front of the camera to spawn.")]
    [SerializeField] private float zDistance = 5f;
    [Tooltip("Leave empty to use the main camera.")]
    [SerializeField] private Camera cam;
    [Tooltip("Seconds before it despawns (0 = never).")]
    [SerializeField] private float lifetime = 5f;

    void Awake()
    {
        if (cam == null) cam = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (prefab == null || cam == null) return;

        Vector2 screenPos = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : Mouse.current.position.ReadValue();

        Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, zDistance));
        GameObject spawned = Instantiate(prefab, worldPos, Quaternion.identity);
        if (lifetime > 0f) Destroy(spawned, lifetime);
    }
}