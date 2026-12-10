using System.Collections;
using UnityEngine;

/// <summary>
/// The gate to the possessed villagers' area behind the village (opened by the PressurePlate).
/// Opens and closes smoothly. Either slides up (portcullis / barricade)
/// or swings open on its hinge (one or two doors).
///
/// Put this on the Legion gate object. For swinging doors, the door's pivot must be at its hinge
/// (tip: make an empty "Hinge" object at the hinge edge, put the door inside it, and use the Hinge as Door).
/// Call Open() / Close() from a PressurePlate, a button, a script, or the context menu (for testing).
/// </summary>
public class LegionDoor : MonoBehaviour
{
    public enum Motion { SlideUp, Swing }

    [Header("Movement")]
    public Motion motion = Motion.SlideUp;
    [Tooltip("The part that moves. Leave empty to move this object.")]
    public Transform door;
    [Tooltip("Optional second door for double gates (swings the opposite way).")]
    public Transform secondDoor;
    [Tooltip("SlideUp: how far it rises, in meters.")]
    public float slideHeight = 4f;
    [Tooltip("Swing: how far each door turns, in degrees. Flip the sign to swing the other way.")]
    public float swingAngle = 90f;
    [Tooltip("Seconds to fully open or close.")]
    public float moveTime = 1.5f;
    public bool startOpen = false;

    [Header("Sound (optional)")]
    public AudioClip openSound;
    public AudioClip closeSound;
    [Range(0f, 1f)] public float volume = 0.8f;

    public bool IsOpen { get; private set; }

    Vector3 closedPos, closedPos2;
    Quaternion closedRot, closedRot2;
    float progress;          // 0 = closed, 1 = open
    Coroutine moving;

    void Awake()
    {
        if (door == null) door = transform;
        closedPos = door.localPosition;
        closedRot = door.localRotation;
        if (secondDoor != null)
        {
            closedPos2 = secondDoor.localPosition;
            closedRot2 = secondDoor.localRotation;
        }
        if (startOpen) { IsOpen = true; progress = 1f; Apply(1f); }
    }

    [ContextMenu("Open")]
    public void Open() => MoveTo(true);

    [ContextMenu("Close")]
    public void Close() => MoveTo(false);

    void MoveTo(bool open)
    {
        if (IsOpen == open && moving == null) return;
        IsOpen = open;
        var clip = open ? openSound : closeSound;
        if (clip != null) AudioSource.PlayClipAtPoint(clip, door.position, volume);
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(Animate(open ? 1f : 0f));
    }

    IEnumerator Animate(float target)
    {
        while (!Mathf.Approximately(progress, target))
        {
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / Mathf.Max(moveTime, 0.01f));
            Apply(Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }
        moving = null;
    }

    void Apply(float t)
    {
        if (motion == Motion.SlideUp)
        {
            door.localPosition = closedPos + Vector3.up * slideHeight * t;
            if (secondDoor != null) secondDoor.localPosition = closedPos2 + Vector3.up * slideHeight * t;
        }
        else
        {
            door.localRotation = closedRot * Quaternion.Euler(0f, swingAngle * t, 0f);
            if (secondDoor != null) secondDoor.localRotation = closedRot2 * Quaternion.Euler(0f, -swingAngle * t, 0f);
        }
    }
}
