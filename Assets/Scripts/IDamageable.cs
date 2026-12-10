using UnityEngine;
 
// Anything that can take damage (training dummies now, real enemies later)
// implements this, so rocks, swords, arrows etc. all damage things the same way.
public interface IDamageable
{
    // hitPoint = where the hit landed, so the target can react in the right direction
    void TakeDamage(float amount, Vector3 hitPoint);
}
 