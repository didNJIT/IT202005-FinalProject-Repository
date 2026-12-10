using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dodge (Tactical Maneuvering): press Z and the knight hops a few meters in the direction
/// he is moving (relative to the camera). Standing still = a quick hop backward.
/// For a short moment at the start he can't be hurt (see IsInvulnerable).
///
/// Put this on PlayerArmature, next to the ThirdPersonController.
/// It uses the controller's own jump for the hop and jump animation, with a lower hop height,
/// and pushes the CharacterController sideways at the same time.
/// It ignores the key while the game is paused or an NPC chat is open.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerDodge : MonoBehaviour
{
    [Header("Input")]
    public Key dodgeKey = Key.Z;

    [Header("Dodge")]
    [Tooltip("How far one dodge carries the knight, in meters.")]
    public float dodgeDistance = 4f;
    [Tooltip("How long the push lasts, in seconds. Shorter = snappier.")]
    public float dodgeDuration = 0.45f;
    [Tooltip("Height of the hop, in meters. Lower = quicker, more like a dive than a jump.")]
    public float hopHeight = 0.5f;
    [Tooltip("Seconds before you can dodge again.")]
    public float cooldown = 0.8f;
    [Tooltip("Seconds of invulnerability from the start of the dodge (enemy hits are ignored).")]
    public float invulnerableTime = 0.35f;

    [Header("Sound (optional)")]
    public AudioClip dodgeSound;
    [Range(0f, 1f)] public float dodgeVolume = 0.6f;

    /// <summary>True during the dodge movement.</summary>
    public bool IsDodging { get; private set; }

    /// <summary>True for the first part of a dodge. PlayerHealth can check this to ignore damage.</summary>
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    CharacterController controller;
    ThirdPersonController tpc;
    StarterAssetsInputs inputs;
    Transform cam;

    float nextDodgeTime;
    float invulnerableUntil;
    float savedJumpHeight = -1f; // -1 = nothing to restore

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
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;   // paused or typing to an NPC
        if (!keyboard[dodgeKey].wasPressedThisFrame) return;
        if (tpc != null && !tpc.Grounded) return;                   // no dodging in mid-air

        StartCoroutine(Dodge(GetDodgeDirection()));
    }

    Vector3 GetDodgeDirection()
    {
        Vector2 move = inputs != null ? inputs.move : Vector2.zero;

        // Not moving: hop backward, away from whatever is in front of you.
        if (move.sqrMagnitude < 0.01f)
        {
            Vector3 back = -transform.forward;
            back.y = 0f;
            return back.normalized;
        }

        // Moving: same direction WASD would move you, relative to where the camera faces.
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

        // Trigger the controller's own jump (gives the hop and the jump animation), lower than normal.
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

            // Fast at the start, easing to a stop: covers exactly dodgeDistance over dodgeDuration.
            float remaining = Mathf.Clamp01(1f - elapsed / dodgeDuration);
            controller.Move(direction * (averageSpeed * 2f * remaining) * dt);

            // The controller reads the jump height the moment it jumps; put the normal value back after that.
            if (frames == 3) RestoreJumpHeight();

            yield return null;
        }

        RestoreJumpHeight();
        if (inputs != null) inputs.jump = false; // don't leave a queued jump behind
        IsDodging = false;
    }

    void RestoreJumpHeight()
    {
        if (tpc != null && savedJumpHeight >= 0f)
        {
            tpc.JumpHeight = savedJumpHeight;
            savedJumpHeight = -1f;
        }
    }

    void OnDisable()
    {
        RestoreJumpHeight();
        IsDodging = false;
    }
}
