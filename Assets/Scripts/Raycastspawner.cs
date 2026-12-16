using UnityEngine;
using UnityEngine.InputSystem;

public class RaycastSpawner : MonoBehaviour
{
    [SerializeField] private GameObject prefab;
    [Tooltip("Tick only the Ground layer.")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("Small extra gap above the surface.")]
    [SerializeField] private float surfaceOffset = 0.05f;
    [Tooltip("Tilt the object to match the slope of the ground.")]
    [SerializeField] private bool alignToSlope = true;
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
        if (Mouse.current == null || !Mouse.current.rightButton.wasPressedThisFrame) return;
        if (Time.timeScale == 0f || NPCChat.IsChatting || prefab == null || cam == null) return;

        Vector2 screenPos = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width / 2f, Screen.height / 2f)
            : Mouse.current.position.ReadValue();

        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, groundMask)) return;

        Quaternion spawnRot = alignToSlope ? Quaternion.FromToRotation(Vector3.up, hit.normal) : Quaternion.identity;
        GameObject spawned = Instantiate(prefab, hit.point, spawnRot);
        PlaceOnSurface(spawned, hit.point);

        if (lifetime > 0f) Destroy(spawned, lifetime);
    }

    void PlaceOnSurface(GameObject obj, Vector3 surfacePoint)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            obj.transform.position = surfacePoint + Vector3.up * 0.5f;
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        float sinkDepth = surfacePoint.y - bounds.min.y;
        obj.transform.position += Vector3.up * (sinkDepth + surfaceOffset);

        if (obj.GetComponent<Rigidbody>() != null) Physics.SyncTransforms();
    }
}