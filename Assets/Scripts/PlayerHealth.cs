using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    [Min(1f)] [SerializeField] private float maxHealth = 100f;

    [Header("Respawn")]
    [Tooltip("Where the knight respawns. Leave empty to use his starting spot.")]
    [SerializeField] private Transform respawnPoint;

    [Header("Health Bar")]
    [SerializeField] private bool showBar = true;

    public float Current { get; private set; }
    public float Max => maxHealth;

    public event Action<float> Damaged;
    public event Action Died;

    private Vector3 startPos;
    private Quaternion startRot;
    private CharacterController controller;
    private GUIStyle labelStyle;

    private static readonly Rect BarRect = new Rect(20, 50, 240, 22);
    private const float BarPadding = 2f;

    void Awake()
    {
        Current = maxHealth;
        startPos = transform.position;
        startRot = transform.rotation;
        controller = GetComponent<CharacterController>();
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
        if (controller != null) controller.enabled = false;

        if (respawnPoint != null) transform.SetPositionAndRotation(respawnPoint.position, respawnPoint.rotation);
        else transform.SetPositionAndRotation(startPos, startRot);

        if (controller != null) controller.enabled = true;
        Current = maxHealth;
    }

    [ContextMenu("Test: take 30 damage")]
    void TestDamage() => TakeDamage(30f);

    void OnGUI()
    {
        if (!showBar) return;

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            labelStyle.normal.textColor = Color.white;
        }

        HudScale.Begin();
        Color old = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(BarRect, Texture2D.whiteTexture);

        float fill = Mathf.Clamp01(Current / maxHealth);
        GUI.color = new Color(0.8f, 0.15f, 0.15f);
        GUI.DrawTexture(new Rect(BarRect.x + BarPadding, BarRect.y + BarPadding,
            (BarRect.width - BarPadding * 2f) * fill, BarRect.height - BarPadding * 2f), Texture2D.whiteTexture);

        GUI.color = old;
        GUI.Label(BarRect, $"Health {Mathf.CeilToInt(Current)}/{Mathf.CeilToInt(maxHealth)}", labelStyle);
        HudScale.End();
    }
}