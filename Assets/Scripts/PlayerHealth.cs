using System;
using UnityEngine;

// Put this on PlayerArmature.
// Simple health with a bar in the top-left. Enemies (imps, possessed villagers) will call TakeDamage() later.
// At 0 health the knight respawns at the Respawn Point (the church door), or where he started if that's empty.
//
// To test without enemies: in Play mode, click the ⋮ on this component → "Test: take 30 damage".
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    [Tooltip("Where the knight respawns. Leave empty to use his starting spot.")]
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private bool showBar = true;

    public float Current { get; private set; }
    public float Max => maxHealth;

    public event Action<float> Damaged;   // amount
    public event Action Died;

    private Vector3 startPos;
    private Quaternion startRot;
    private Texture2D white;

    void Awake()
    {
        Current = maxHealth;
        startPos = transform.position;
        startRot = transform.rotation;
    }

    public void TakeDamage(float amount)
    {
        if (amount <= 0f || Current <= 0f) return;
        Current = Mathf.Max(0f, Current - amount);
        Damaged?.Invoke(amount);
        if (Current <= 0f) Die();
    }

    public void Heal(float amount)
    {
        if (amount <= 0f) return;
        Current = Mathf.Min(maxHealth, Current + amount);
    }

    void Die()
    {
        Died?.Invoke();
        Respawn();
    }

    void Respawn()
    {
        // The CharacterController has to be off to teleport the player
        var cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;

        if (respawnPoint != null) transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);
        else transform.SetPositionAndRotation(startPos, startRot);

        if (cc != null) cc.enabled = true;
        Current = maxHealth;
    }

    [ContextMenu("Test: take 30 damage")]
    void TestDamage() => TakeDamage(30f);

    void OnGUI()
    {
        if (!showBar) return;
        HudScale.Begin();
        if (white == null) white = Texture2D.whiteTexture;

        Rect back = new Rect(20, 50, 240, 22);
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(back, white);
        GUI.color = new Color(0.8f, 0.15f, 0.15f);
        GUI.DrawTexture(new Rect(back.x + 2, back.y + 2, (back.width - 4) * (Current / maxHealth), back.height - 4), white);
        GUI.color = old;

        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(back, $"Health {Mathf.CeilToInt(Current)}/{Mathf.CeilToInt(maxHealth)}", style);
        HudScale.End();
    }
    
}
