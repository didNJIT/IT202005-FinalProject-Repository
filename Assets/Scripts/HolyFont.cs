using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the holy water font (basin) inside or in front of the church.
// Needs a Collider with "Is Trigger" ticked, sized a bit bigger than the font.
// Walk up and press E to refill all Holy Water flasks.
public class HolyFont : MonoBehaviour
{
    [SerializeField] private AudioClip refillSound;
    [SerializeField] private bool showPrompt = true;

    private HolyWaterThrower playerInRange;

    void OnTriggerEnter(Collider other)
    {
        var thrower = other.GetComponentInParent<HolyWaterThrower>();
        if (thrower != null) playerInRange = thrower;
    }

    void OnTriggerExit(Collider other)
    {
        if (other.GetComponentInParent<HolyWaterThrower>() == playerInRange) playerInRange = null;
    }

    void Update()
    {
        if (playerInRange == null || Keyboard.current == null) return;
        if (Keyboard.current.eKey.wasPressedThisFrame && playerInRange.Flasks < playerInRange.MaxFlasks)
        {
            playerInRange.Refill();
            if (refillSound != null) AudioSource.PlayClipAtPoint(refillSound, transform.position);
        }
    }

    void OnGUI()
    {
        if (!showPrompt || playerInRange == null) return;
        string msg = playerInRange.Flasks < playerInRange.MaxFlasks
            ? "Press E to fill your flasks with holy water"
            : "Your flasks are full";
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
        GUI.Label(new Rect(0, Screen.height * 0.7f, Screen.width, 40), msg, style);
    }
}
