using System.Collections;
using UnityEngine;

public class TrainingDummy : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;

    [Header("Hit Flash")]
    [SerializeField] private Color flashColor = Color.red;
    [SerializeField] private float flashTime = 0.15f;

    [Header("Launch On Defeat")]
    [SerializeField] private float launchForce = 8f;
    [SerializeField] private float launchUpForce = 6f;
    [SerializeField] private float spinForce = 10f;
    [SerializeField] private float dummyMass = 5f;
    [Tooltip("Seconds it lies there after being launched.")]
    [SerializeField] private float timeBeforeVanish = 2.5f;
    [Tooltip("Seconds hidden before coming back.")]
    [SerializeField] private float respawnDelay = 2f;

    [Header("Movement (optional)")]
    [SerializeField] private bool followPlayer = false;
    [SerializeField] private float moveSpeed = 1.5f;
    [Tooltip("Starts walking when the player is this close.")]
    [SerializeField] private float detectRange = 12f;
    [Tooltip("Stops this far from the player.")]
    [SerializeField] private float stopDistance = 2f;
    [Tooltip("Leave empty to find the object tagged Player.")]
    [SerializeField] private Transform player;

    private float health;
    private bool isDead;
    private Vector3 startPosition;
    private Quaternion startRotation;

    private Renderer[] renderers;
    private Collider[] colliders;
    private Color[] originalColors;
    private bool[] rendererStartsOn;
    private bool[] colliderStartsOn;

    private Coroutine flashRoutine;

    void Start()
    {
        health = maxHealth;
        startPosition = transform.position;
        startRotation = transform.rotation;

        RememberParts();

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    void RememberParts()
    {
        renderers = GetComponentsInChildren<Renderer>();
        originalColors = new Color[renderers.Length];
        rendererStartsOn = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalColors[i] = renderers[i].material.color;
            rendererStartsOn[i] = renderers[i].enabled;
        }

        colliders = GetComponentsInChildren<Collider>();
        colliderStartsOn = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
            colliderStartsOn[i] = colliders[i].enabled;
    }

    void Update()
    {
        if (!followPlayer || isDead || player == null) return;

        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        if (distance >= detectRange || distance <= stopDistance) return;

        Vector3 dir = toPlayer.normalized;
        transform.position += dir * moveSpeed * Time.deltaTime;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 5f * Time.deltaTime);
    }

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (isDead) return;

        health -= amount;
        Debug.Log($"{name} took {amount:0} damage ({Mathf.Max(health, 0):0}/{maxHealth:0})");

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash());

        if (health <= 0f) StartCoroutine(LaunchAndRespawn(hitPoint));
    }

    IEnumerator Flash()
    {
        SetColor(flashColor);
        yield return new WaitForSeconds(flashTime);
        RestoreColors();
        flashRoutine = null;
    }

    IEnumerator LaunchAndRespawn(Vector3 hitPoint)
    {
        isDead = true;

        Vector3 away = transform.position - hitPoint;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) away = -transform.forward;
        away.Normalize();

        Rigidbody rb = GetComponent<Rigidbody>();
        bool addedRigidbody = rb == null;
        if (addedRigidbody) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.mass = dummyMass;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        rb.AddForce(away * launchForce + Vector3.up * launchUpForce, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * spinForce, ForceMode.VelocityChange);

        yield return new WaitForSeconds(timeBeforeVanish);

        SetVisible(false);

        if (addedRigidbody)
        {
            Destroy(rb);
        }
        else
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        yield return new WaitForSeconds(respawnDelay);

        transform.SetPositionAndRotation(startPosition, startRotation);
        health = maxHealth;
        RestoreColors();
        SetVisible(true);
        isDead = false;
    }

    void SetVisible(bool visible)
    {
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = visible && rendererStartsOn[i];
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = visible && colliderStartsOn[i];
    }

    void SetColor(Color c)
    {
        foreach (Renderer r in renderers) r.material.color = c;
    }

    void RestoreColors()
    {
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].material.color = originalColors[i];
    }
}