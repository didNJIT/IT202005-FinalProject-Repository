using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PrayerUnlockZone : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private AudioClip unlockSound;
    [Tooltip("Optional glow effect played on the player when he learns the prayer.")]
    [SerializeField] private GameObject unlockVFX;

    void Reset() => GetComponent<Collider>().isTrigger = true;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        var prayer = other.GetComponentInParent<PrayerSystem>();
        if (prayer == null)
        {
            Debug.LogWarning("PrayerUnlockZone: the player has no PrayerSystem component.", this);
            return;
        }

        if (!prayer.UnlockOurFather()) return;

        if (unlockSound != null) AudioSource.PlayClipAtPoint(unlockSound, other.transform.position, 0.9f);
        if (unlockVFX != null)
            Destroy(Instantiate(unlockVFX, other.transform.position, Quaternion.identity, other.transform), 4f);
    }
}
