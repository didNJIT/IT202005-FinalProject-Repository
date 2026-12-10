using UnityEngine;
 
// Put this on the thrown rock prefab. When it hits something damageable
// hard enough, it deals damage once.
public class DamageOnImpact : MonoBehaviour
{
    public float damage = 25f;
    public float minImpactSpeed = 3f;   // slow bumps and rolling don't count
    public bool onlyFirstHit = true;    // a rock damages once, then it's just a rock
 
    private bool hasHit;
 
    void OnCollisionEnter(Collision collision)
    {
        if (onlyFirstHit && hasHit) return;
        if (collision.relativeVelocity.magnitude < minImpactSpeed) return;
 
        IDamageable target = collision.collider.GetComponentInParent<IDamageable>();
        if (target != null)
        {
            Vector3 hitPoint = collision.GetContact(0).point;
            target.TakeDamage(damage, hitPoint);
            hasHit = true;
        }
    }
}
 