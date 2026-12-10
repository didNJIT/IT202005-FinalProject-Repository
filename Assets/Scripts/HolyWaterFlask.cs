using System.Collections.Generic;
using UnityEngine;

// Put this on the HolyWaterFlask prefab (root object, next to the Rigidbody).
// On the first solid hit: shatter, splash-damage everything in a radius, push rigidbodies away,
// spawn the splash effect + glass sound, then destroy the flask.
[RequireComponent(typeof(Rigidbody))]
public class HolyWaterFlask : MonoBehaviour
{
    [Header("Splash")]
    [SerializeField] private float splashRadius = 3f;
    [SerializeField] private float damage = 40f;
    [Tooltip("Objects tagged 'Demon' take damage x this. (Holy water burns demons.)")]
    [SerializeField] private float demonMultiplier = 2f;
    [Tooltip("Damage falls off toward the edge of the splash. 0 = no falloff, 1 = edge takes 0.")]
    [Range(0f, 1f)] [SerializeField] private float falloff = 0.5f;

    [Header("Physics push")]
    [SerializeField] private float pushForce = 6f;
    [SerializeField] private float upwardsModifier = 0.5f;

    [Header("Effects")]
    [Tooltip("Splash particle prefab (e.g. from the NAMU Stylized Water Effect pack).")]
    [SerializeField] private GameObject splashVFX;
    [SerializeField] private float vfxLifetime = 3f;
    [SerializeField] private AudioClip shatterSound;
    [Range(0f, 1f)] [SerializeField] private float shatterVolume = 0.9f;

    [Header("Safety")]
    [Tooltip("Shatter anyway after this many seconds (e.g. if it lands somewhere odd).")]
    [SerializeField] private float maxLifetime = 6f;

    private bool shattered;
    private Rigidbody rb;
    private Vector3 lastPos;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        lastPos = rb.position;
        Invoke(nameof(ShatterHere), maxLifetime);
    }

    // Backup for fast flasks: if it moved THROUGH something since last physics step, shatter there.
    void FixedUpdate()
    {
        if (shattered) return;
        Vector3 pos = rb.position;
        Vector3 delta = pos - lastPos;
        float dist = delta.magnitude;

        if (dist > 0.001f &&
            Physics.Raycast(lastPos, delta / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            bool isSelf = hit.collider.attachedRigidbody == rb;
            bool isPlayer = hit.collider.GetComponentInParent<HolyWaterThrower>() != null;
            if (!isSelf && !isPlayer)
            {
                Shatter(hit.point, hit.normal);
                return;
            }
        }
        lastPos = pos;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (shattered) return;
        if (collision.contactCount > 0)
            Shatter(collision.GetContact(0).point, collision.GetContact(0).normal);
        else
            Shatter(transform.position, Vector3.up);
    }

    void ShatterHere() { if (!shattered) Shatter(transform.position, Vector3.up); }

    void Shatter(Vector3 point, Vector3 normal)
    {
        shattered = true;

        // 1. Effects
        if (splashVFX != null)
        {
            GameObject fx = Instantiate(splashVFX, point, Quaternion.LookRotation(normal));
            Destroy(fx, vfxLifetime);
        }
        if (shatterSound != null)
            AudioSource.PlayClipAtPoint(shatterSound, point, shatterVolume);

        // 2. Damage + push everything in the splash
        Collider[] hits = Physics.OverlapSphere(point, splashRadius, ~0, QueryTriggerInteraction.Ignore);
        var damaged = new HashSet<IDamageable>();    // an enemy with several colliders only gets hit once
        var pushed  = new HashSet<Rigidbody>();

        foreach (Collider col in hits)
        {
            if (col.attachedRigidbody != null && col.attachedRigidbody.gameObject == gameObject) continue; // skip ourselves

            float dist = Vector3.Distance(point, col.ClosestPoint(point));
            float t = Mathf.Clamp01(dist / splashRadius);
            float scaled = damage * (1f - falloff * t);

            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target != null && damaged.Add(target))
            {
                Component targetComp = target as Component;
                if (targetComp != null && targetComp.CompareTag("Demon")) scaled *= demonMultiplier;
                target.TakeDamage(scaled, col.ClosestPoint(point));
            }

            Rigidbody rb = col.attachedRigidbody;
            if (rb != null && !rb.isKinematic && pushed.Add(rb))
                rb.AddExplosionForce(pushForce, point, splashRadius, upwardsModifier, ForceMode.VelocityChange);
        }

        Destroy(gameObject);
    }

    // Shows the splash radius in the Scene view when the prefab is selected.
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, splashRadius);
    }
}