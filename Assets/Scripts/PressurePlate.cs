using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider))]
public class PressurePlate : MonoBehaviour
{
    [Header("Weight")]
    [Tooltip("Total Rigidbody mass needed to press the plate. One default rock = 1.")]
    [SerializeField] private float requiredMass = 1f;
    [Tooltip("Optional: only objects with this tag count (e.g. \"Rock\"). Leave empty to count any Rigidbody.")]
    [SerializeField] private string requiredTag = "";
    [Tooltip("Once pressed, stay pressed even if the rock is removed or destroyed.")]
    [SerializeField] private bool stayActivated = true;

    [Header("What it opens")]
    [Tooltip("The Legion door this plate opens.")]
    [SerializeField] private LegionDoor legionDoor;
    [Tooltip("Anything else that should happen when the plate is pressed (sounds, messages, lights...).")]
    [SerializeField] private UnityEvent onActivated;
    [SerializeField] private UnityEvent onDeactivated;

    [Header("Look and sound")]
    [Tooltip("The visible plate. It sinks a little when pressed.")]
    [SerializeField] private Transform plateVisual;
    [SerializeField] private float pressDepth = 0.05f;
    [SerializeField] private float pressSpeed = 4f;
    [Tooltip("Optional: tint the plate when pressed.")]
    [SerializeField] private Renderer plateRenderer;
    [SerializeField] private Color pressedColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] private AudioClip pressSound;
    [Range(0f, 1f)] [SerializeField] private float pressVolume = 0.8f;

    public bool IsPressed { get; private set; }
    public float CurrentMass { get; private set; }

    private const float RecheckInterval = 0.25f;

    private readonly Dictionary<Rigidbody, int> bodies = new Dictionary<Rigidbody, int>();
    private readonly List<Rigidbody> gone = new List<Rigidbody>();
    private Vector3 visualUpPos;
    private Color originalColor;
    private float nextCheck;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void Awake()
    {
        if (plateVisual != null) visualUpPos = plateVisual.localPosition;
        if (plateRenderer != null) originalColor = plateRenderer.material.color;
    }

    void OnTriggerEnter(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null || !Counts(rb)) return;

        bodies.TryGetValue(rb, out int n);
        bodies[rb] = n + 1;
        Evaluate();
    }

    void OnTriggerExit(Collider other)
    {
        var rb = other.attachedRigidbody;
        if (rb == null || !bodies.TryGetValue(rb, out int n)) return;

        if (n <= 1) bodies.Remove(rb);
        else bodies[rb] = n - 1;
        Evaluate();
    }

    void Update()
    {
        if (bodies.Count > 0 && Time.time >= nextCheck)
        {
            nextCheck = Time.time + RecheckInterval;
            Evaluate();
        }

        if (plateVisual != null)
        {
            Vector3 target = visualUpPos + (IsPressed ? Vector3.down * pressDepth : Vector3.zero);
            plateVisual.localPosition = Vector3.MoveTowards(plateVisual.localPosition, target, pressSpeed * Time.deltaTime);
        }
    }

    bool Counts(Rigidbody rb) => string.IsNullOrEmpty(requiredTag) || rb.CompareTag(requiredTag);

    void Evaluate()
    {
        float mass = 0f;
        gone.Clear();

        foreach (var kv in bodies)
        {
            Rigidbody rb = kv.Key;
            if (rb == null || !rb.gameObject.activeInHierarchy) gone.Add(rb);
            else mass += rb.mass;
        }
        foreach (var rb in gone) bodies.Remove(rb);

        CurrentMass = mass;

        bool heavyEnough = mass >= requiredMass - 0.001f;
        if (heavyEnough && !IsPressed) Press();
        else if (!heavyEnough && IsPressed && !stayActivated) Release();
    }

    void Press()
    {
        IsPressed = true;
        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position, pressVolume);
        if (plateRenderer != null) plateRenderer.material.color = pressedColor;
        if (legionDoor != null) legionDoor.Open();
        onActivated?.Invoke();
        Debug.Log($"[PressurePlate] Pressed with {CurrentMass:0.##} kg on it.");
    }

    void Release()
    {
        IsPressed = false;
        if (plateRenderer != null) plateRenderer.material.color = originalColor;
        if (legionDoor != null) legionDoor.Close();
        onDeactivated?.Invoke();
    }
}