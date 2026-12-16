using UnityEngine;

public class DamageOnImpact : MonoBehaviour
{
    [SerializeField] private float damage = 25f;
    [SerializeField] private float minImpactSpeed = 3f;
    [SerializeField] private bool onlyFirstHit = true;

    private bool hasHit;

    void OnCollisionEnter(Collision collision)
    {
        if (onlyFirstHit && hasHit) return;
        if (collision.relativeVelocity.magnitude < minImpactSpeed) return;

        var target = collision.collider.GetComponentInParent<IDamageable>();
        if (target == null) return;

        target.TakeDamage(damage, collision.GetContact(0).point);
        hasHit = true;
    }
}