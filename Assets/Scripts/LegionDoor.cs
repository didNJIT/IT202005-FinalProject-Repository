using System.Collections;
using UnityEngine;

public class LegionDoor : MonoBehaviour
{
    public enum Motion { SlideUp, Swing }

    [Header("Movement")]
    [SerializeField] private Motion motion = Motion.SlideUp;
    [Tooltip("The part that moves. Leave empty to move this object.")]
    [SerializeField] private Transform door;
    [Tooltip("Optional second door for double gates (swings the opposite way).")]
    [SerializeField] private Transform secondDoor;
    [Tooltip("SlideUp: how far it rises, in meters.")]
    [SerializeField] private float slideHeight = 4f;
    [Tooltip("Swing: how far each door turns, in degrees. Flip the sign to swing the other way.")]
    [SerializeField] private float swingAngle = 90f;
    [Tooltip("Seconds to fully open or close.")]
    [SerializeField] private float moveTime = 1.5f;
    [SerializeField] private bool startOpen = false;

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip closeSound;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    public bool IsOpen { get; private set; }

    private Vector3 closedPos, closedPos2;
    private Quaternion closedRot, closedRot2;
    private float progress;
    private Coroutine moving;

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

        if (startOpen)
        {
            IsOpen = true;
            progress = 1f;
            Apply(1f);
        }
    }

    [ContextMenu("Open")]
    public void Open() => MoveTo(true);

    [ContextMenu("Close")]
    public void Close() => MoveTo(false);

    void MoveTo(bool open)
    {
        if (IsOpen == open) return;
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