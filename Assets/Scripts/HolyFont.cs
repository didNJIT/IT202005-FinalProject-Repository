using UnityEngine;
using UnityEngine.InputSystem;

public class HolyFont : MonoBehaviour
{
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private AudioClip refillSound;
    [SerializeField] private bool showPrompt = true;

    private HolyWaterThrower playerInRange;
    private GUIStyle promptStyle;

    private bool PlayerNeedsWater => playerInRange.Flasks < playerInRange.MaxFlasks;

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
        if (Time.timeScale == 0f || NPCChat.IsChatting) return;
        if (!Keyboard.current[interactKey].wasPressedThisFrame || !PlayerNeedsWater) return;

        playerInRange.Refill();
        if (refillSound != null) AudioSource.PlayClipAtPoint(refillSound, transform.position);
    }

    void OnGUI()
    {
        if (!showPrompt || playerInRange == null) return;

        if (promptStyle == null)
            promptStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };

        string msg = PlayerNeedsWater
            ? $"Press {interactKey} to fill your flasks with holy water"
            : "Your flasks are full";
        GUI.Label(new Rect(0, Screen.height * 0.7f, Screen.width, 40), msg, promptStyle);
    }
}