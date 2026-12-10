using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Physics pressure plate: weighs the Rigidbodies resting on it (their total mass).
/// When the total reaches Required Mass, the plate sinks, clicks and opens the linked LegionDoor.
///
/// Setup:
///   PressurePlate (this script + a BoxCollider with Is Trigger ON, a bit taller than the plate)
///     └ PlateTop (a flat cube with a normal, solid collider so rocks can rest on it)
///
/// Only objects with a Rigidbody count (thrown rocks, physics rocks). The player
/// (CharacterController, no Rigidbody) does not press it.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PressurePlate : MonoBehaviour
{
    [Header("Weight")]
    [Tooltip("Total Rigidbody mass needed to press the plate. One default rock = 1.")]
    public float requiredMass = 1f;
    [Tooltip("Optional: only objects with this tag count (e.g. \"Rock\"). Leave empty to count any Rigidbody.")]
    public string requiredTag = "";
    [Tooltip("Once pressed, stay pressed even if the rock is removed or destroyed.")]
    public bool stayActivated = true;

    [Header("What it opens")]
    [Tooltip("The Legion door this plate opens.")]
    public LegionDoor legionDoor;
    [Tooltip("Anything else that should happen when the plate is pressed (sounds, messages, lights...).")]
    public UnityEvent onActivated;
    public UnityEvent onDeactivated;

    [Header("Look and sound")]
    [Tooltip("The visible plate. It sinks a little when pressed.")]
    public Transform plateVisual;
    public float pressDepth = 0.05f;
    public float pressSpeed = 4f;
    [Tooltip("Optional: tint the plate when pressed.")]
    public Renderer plateRenderer;
    public Color pressedColor = new Color(1f, 0.85f, 0.3f);
    public AudioClip pressSound;
    [Range(0f, 1f)] public float pressVolume = 0.8f;

    public bool IsPressed { get; private set; }
    public float CurrentMass { get; private set; }

    // Rigidbody -> number of its colliders inside the trigger
    readonly Dictionary<Rigidbody, int> bodies = new Dictionary<Rigidbody, int>();
    Vector3 visualUpPos;
    Color originalColor;
    float nextCheck;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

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
        if (n <= 1) bodies.Remove(rb); else bodies[rb] = n - 1;
        Evaluate();
    }

    void Update()
    {
        // Rocks can be destroyed while sitting on the plate (no Exit event), so re-check now and then.
        if (bodies.Count > 0 && Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.25f;
            Evaluate();
        }

        // Sink / rise smoothly.
        if (plateVisual != null)
        {
            Vector3 target = visualUpPos + (IsPressed ? Vector3.down * pressDepth : Vector3.zero);
            plateVisual.localPosition = Vector3.MoveTowards(plateVisual.localPosition, target, pressSpeed * Time.deltaTime);
        }
    }

    bool Counts(Rigidbody rb) =>
        string.IsNullOrEmpty(requiredTag) || rb.CompareTag(requiredTag) || rb.gameObject.CompareTag(requiredTag);

    void Evaluate()
    {
        // Drop rocks that were destroyed.
        var gone = new List<Rigidbody>();
        float mass = 0f;
        foreach (var kv in bodies)
        {
            if (kv.Key == null) gone.Add(kv.Key);
            else mass += kv.Key.mass;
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
