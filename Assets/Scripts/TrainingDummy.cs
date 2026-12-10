using System.Collections;
using UnityEngine;
 
// A harmless enemy for the training area. Takes damage, flashes red, and on the
// final hit gets LAUNCHED away from the hit (Smash Bros training-bag style),
// tumbles, then respawns at its starting spot. Never hurts the player.
// Optionally walks slowly toward the player so there's a moving target.
//
// Setup: put this on a GameObject that has a Collider (e.g. a Capsule).
public class TrainingDummy : MonoBehaviour, IDamageable
{
    [Header("Health")]
    public float maxHealth = 100f;
 
    [Header("Hit Flash")]
    public Color flashColor = Color.red;
    public float flashTime = 0.15f;
 
    [Header("Launch On Defeat")]
    public float launchForce = 8f;      // how far it gets knocked back
    public float launchUpForce = 6f;    // how high it pops up
    public float spinForce = 10f;       // how much it tumbles
    public float dummyMass = 5f;
    public float timeBeforeVanish = 2.5f; // seconds it lies there after landing
    public float respawnDelay = 2f;       // seconds hidden before coming back
 
    [Header("Movement (optional)")]
    public bool followPlayer = false;
    public float moveSpeed = 1.5f;
    public float detectRange = 12f;     // starts walking when the player is this close
    public float stopDistance = 2f;     // stops this far from the player
    public Transform player;            // auto-finds the object tagged "Player" if empty
 
    private float health;
    private bool isDead;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Renderer[] renderers;
    private Collider[] colliders;
    private Color[] originalColors;
    private bool[] rendererStartsOn;    // remembers which parts were visible at the start
    private bool[] colliderStartsOn;    // (e.g. a hidden capsule renderer stays hidden)
    private Rigidbody rb;
    private bool addedRigidbody;
 
    void Start()
    {
        health = maxHealth;
        startPosition = transform.position;
        startRotation = transform.rotation;
 
        renderers = GetComponentsInChildren<Renderer>();
        colliders = GetComponentsInChildren<Collider>();
        originalColors = new Color[renderers.Length];
        rendererStartsOn = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalColors[i] = renderers[i].material.color;
            rendererStartsOn[i] = renderers[i].enabled;
        }
 
        colliderStartsOn = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
            colliderStartsOn[i] = colliders[i].enabled;
 
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
    }
 
    void Update()
    {
        if (!followPlayer || isDead || player == null) return;
 
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;                                  // stay on the ground
        float distance = toPlayer.magnitude;
 
        if (distance < detectRange && distance > stopDistance)
        {
            Vector3 dir = toPlayer.normalized;
            transform.position += dir * moveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), 5f * Time.deltaTime);
        }
    }
 
    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (isDead) return;
 
        health -= amount;
        Debug.Log($"{name} took {amount:0} damage ({Mathf.Max(health, 0):0}/{maxHealth:0})");
 
        StopCoroutine(nameof(Flash));
        StartCoroutine(nameof(Flash));
 
        if (health <= 0f) StartCoroutine(LaunchAndRespawn(hitPoint));
    }
 
    IEnumerator Flash()
    {
        SetColor(flashColor);
        yield return new WaitForSeconds(flashTime);
        RestoreColors();
    }
 
    IEnumerator LaunchAndRespawn(Vector3 hitPoint)
    {
        isDead = true;
 
        // Push direction: away from where it was hit, flattened to the ground
        Vector3 away = transform.position - hitPoint;
        away.y = 0f;
        if (away.sqrMagnitude < 0.001f) away = -transform.forward;
        away.Normalize();
 
        // Turn physics on (use an existing Rigidbody, or add a temporary one)
        rb = GetComponent<Rigidbody>();
        addedRigidbody = rb == null;
        if (addedRigidbody) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = false;
        rb.mass = dummyMass;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
 
        // Launch it
        rb.AddForce(away * launchForce + Vector3.up * launchUpForce, ForceMode.VelocityChange);
        rb.AddTorque(Random.insideUnitSphere * spinForce, ForceMode.VelocityChange);
 
        // Let it fly, land and lie there for a moment
        yield return new WaitForSeconds(timeBeforeVanish);
 
        // Disappear
        SetVisible(false);
 
        // Turn physics back off
        if (addedRigidbody) Destroy(rb);
        else { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
 
        yield return new WaitForSeconds(respawnDelay);
 
        // Come back at the start, fully healed
        transform.SetPositionAndRotation(startPosition, startRotation);
        health = maxHealth;
        RestoreColors();
        SetVisible(true);
        isDead = false;
    }
 
    void SetVisible(bool visible)
    {
        // Only turn back on the parts that were on to begin with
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