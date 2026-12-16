using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerDodge : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private Key dodgeKey = Key.Z;

    [Header("Dodge")]
    [Tooltip("How far one dodge carries the knight, in meters.")]
    [SerializeField] private float dodgeDistance = 4f;
    [Tooltip("How long the push lasts, in seconds. Shorter = snappier.")]
    [SerializeField] private float dodgeDuration = 0.45f;
    [Tooltip("Height of the hop, in meters. Lower = quicker, more like a dive than a jump.")]
    [SerializeField] private float hopHeight = 0.5f;
    [Tooltip("Seconds before you can dodge again.")]
    [SerializeField] private float cooldown = 0.8f;
    [Tooltip("Seconds of invulnerability from the start of the dodge (enemy hits are ignored).")]
    [SerializeField] private float invulnerableTime = 0.35f;

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip dodgeSound;
    [Range(0f, 1f)] [SerializeField] private float dodgeVolume = 0.6f;

    public bool IsDodging { get; private set; }
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    private const int JumpRestoreFrame = 3;

    private CharacterController controller;
    private ThirdPersonController tpc;
    private StarterAssetsInputs inputs;
    private Transform cam;

    private float nextDodgeTime;
    private float invulnerableUntil;
    private float savedJumpHeight = -1f;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        tpc = GetComponent<ThirdPersonController>();
        inputs = GetComponent<StarterAssetsInputs>();
        if (Camera.main != null) cam = Camera.main.transform;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || IsDodging || Time.time < nextDodgeTime) return;
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;
        if (!keyboard[dodgeKey].wasPressedThisFrame) return;
        if (tpc != null && !tpc.Grounded) return;

        StartCoroutine(Dodge(GetDodgeDirection()));
    }

    Vector3 GetDodgeDirection()
    {
        Vector2 move = inputs != null ? inputs.move : Vector2.zero;

        if (move.sqrMagnitude < 0.01f)
        {
            Vector3 back = -transform.forward;
            back.y = 0f;
            return back.normalized;
        }

        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        float yaw = cam != null ? cam.eulerAngles.y : transform.eulerAngles.y;
        return (Quaternion.Euler(0f, yaw, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
    }

    IEnumerator Dodge(Vector3 direction)
    {
        IsDodging = true;
        nextDodgeTime = Time.time + cooldown;
        invulnerableUntil = Time.time + invulnerableTime;

        if (dodgeSound != null)
            AudioSource.PlayClipAtPoint(dodgeSound, transform.position, dodgeVolume);

        if (tpc != null && inputs != null)
        {
            savedJumpHeight = tpc.JumpHeight;
            tpc.JumpHeight = hopHeight;
            inputs.jump = true;
        }

        float elapsed = 0f;
        int frames = 0;
        float averageSpeed = dodgeDistance / Mathf.Max(dodgeDuration, 0.01f);

        while (elapsed < dodgeDuration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            frames++;

            float remaining = Mathf.Clamp01(1f - elapsed / dodgeDuration);
            controller.Move(direction * (averageSpeed * 2f * remaining) * dt);

            if (frames == JumpRestoreFrame) RestoreJumpHeight();

            yield return null;
        }

        EndDodge();
    }

    void EndDodge()
    {
        RestoreJumpHeight();
        if (inputs != null) inputs.jump = false;
        IsDodging = false;
    }

    void RestoreJumpHeight()
    {
        if (tpc == null || savedJumpHeight < 0f) return;
        tpc.JumpHeight = savedJumpHeight;
        savedJumpHeight = -1f;
    }

    void OnDisable()
    {
        StopAllCoroutines();
        EndDodge();
    }
}