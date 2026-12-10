using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on PlayerArmature (same object as the Animator and ThirdPersonController).
// Left Click: plays the "Attack" animation, then partway through the swing
// damages every IDamageable in an arc in front of the knight.
public class PlayerSwordAttack : MonoBehaviour
{
    [Header("Animation")]
    [Tooltip("Name of the Trigger parameter in the Animator.")]
    [SerializeField] private string attackTrigger = "Attack";

    [Header("Timing")]
    [Tooltip("Seconds between swings.")]
    [SerializeField] private float cooldown = 0.6f;
    [Tooltip("Seconds after clicking before the blade 'lands'. Match this to the animation.")]
    [SerializeField] private float hitDelay = 0.3f;

    [Header("Hit area")]
    [SerializeField] private float damage = 25f;
    [Tooltip("How far in front of the knight the hit area sits.")]
    [SerializeField] private float reach = 1.2f;
    [Tooltip("Size of the hit area.")]
    [SerializeField] private float hitRadius = 1.0f;
    [Tooltip("Height of the hit area (about chest height).")]
    [SerializeField] private float hitHeight = 1.0f;
    [Tooltip("Small shove on anything with a Rigidbody.")]
    [SerializeField] private float knockback = 3f;

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip hitSound;

    private Animator animator;
    private float nextAttackTime;

    void Awake() => animator = GetComponent<Animator>();

    void Update()
    {
        if (Mouse.current == null) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;   // don't swing while clicking pause-menu buttons

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + cooldown;
            if (animator != null) animator.SetTrigger(attackTrigger);
            if (swingSound != null) AudioSource.PlayClipAtPoint(swingSound, transform.position, 0.8f);
            StartCoroutine(HitAfterDelay());
        }
    }

    IEnumerator HitAfterDelay()
    {
        yield return new WaitForSeconds(hitDelay);

        Vector3 center = HitCenter();
        Collider[] hits = Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore);
        var damaged = new HashSet<IDamageable>();
        bool hitSomething = false;

        foreach (Collider col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;   // don't hit ourselves

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && damaged.Add(target))
            {
                target.TakeDamage(damage, col.ClosestPoint(transform.position + Vector3.up * hitHeight));
                hitSomething = true;
            }

            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic)
                rb.AddForce((transform.forward + Vector3.up * 0.3f) * knockback, ForceMode.VelocityChange);
        }

        if (hitSomething && hitSound != null)
            AudioSource.PlayClipAtPoint(hitSound, center, 0.9f);
    }

    Vector3 HitCenter() => transform.position + Vector3.up * hitHeight + transform.forward * reach;

    // Red sphere in the Scene view = where the sword hits. Select PlayerArmature to see it.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
        Gizmos.DrawWireSphere(HitCenter(), hitRadius);
    }
}
