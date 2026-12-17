using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSwordAttack : MonoBehaviour
{
    [Header("Animation")]
    
    [SerializeField] private string attackTrigger = "Attack";
    [Header("Timing")]
    [SerializeField] private float cooldown = 0.6f;
    [SerializeField] private float hitDelay = 0.3f;

    [Header("Hit area")]
    [SerializeField] private float damage = 25f;
    [SerializeField] private float reach = 1.2f;
    [SerializeField] private float hitRadius = 1.0f;
    [SerializeField] private float hitHeight = 1.0f;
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
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (!Mouse.current.leftButton.wasPressedThisFrame || Time.time < nextAttackTime) return;

        nextAttackTime = Time.time + cooldown;
        if (animator != null) animator.SetTrigger(attackTrigger);
        if (swingSound != null) AudioSource.PlayClipAtPoint(swingSound, transform.position, 0.8f);
        StartCoroutine(HitAfterDelay());
    }

    IEnumerator HitAfterDelay()
    {
        yield return new WaitForSeconds(hitDelay);

        Vector3 center = HitCenter();
        Collider[] hits = Physics.OverlapSphere(center, hitRadius, ~0, QueryTriggerInteraction.Ignore);
        var damaged = new HashSet<IDamageable>();
        var pushed = new HashSet<Rigidbody>();

        foreach (Collider col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;

            var target = col.GetComponentInParent<IDamageable>();
            if (target != null && damaged.Add(target))
                target.TakeDamage(damage, col.ClosestPoint(transform.position + Vector3.up * hitHeight));

            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic && pushed.Add(rb))
                rb.AddForce((transform.forward + Vector3.up * 0.3f) * knockback, ForceMode.VelocityChange);
        }

        if (damaged.Count > 0 && hitSound != null)
            AudioSource.PlayClipAtPoint(hitSound, center, 0.9f);
    }

    Vector3 HitCenter() => transform.position + Vector3.up * hitHeight + transform.forward * reach;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.4f);
        Gizmos.DrawWireSphere(HitCenter(), hitRadius);
    }
}