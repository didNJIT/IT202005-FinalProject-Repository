using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A villager possessed by one of Legion's demons.
/// - Waits where you placed him. When the knight comes within Detect Range, he taunts and chases (NavMeshAgent).
/// - In reach, he attacks: a short wind-up, then damage to PlayerHealth (a well-timed dodge avoids it).
/// - Takes damage from the sword, rocks and holy water through IDamageable.
/// - At 0 health he is FREED, not killed: he stops fighting, turns back to his normal colors,
///   thanks the knight and walks home to the village. Optionally an NPCChat on him switches on.
///
/// Put this on each possessed villager, together with a NavMeshAgent. The NavMesh must be baked.
/// Tip: tag him "Demon" so holy water does double damage (your flask already does that for the tag).
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class PossessedVillager : MonoBehaviour, IDamageable
{
    public enum State { Idle, Chase, Attack, Returning, Freed }

    [Header("Health")]
    public float maxHealth = 60f;

    [Header("Senses")]
    [Tooltip("He notices the knight within this distance.")]
    public float detectRange = 12f;
    [Tooltip("He gives up the chase beyond this distance and goes back to his spot.")]
    public float loseRange = 22f;
    public string playerTag = "Player";

    [Header("Movement")]
    public float chaseSpeed = 3.2f;
    public float returnSpeed = 2f;

    [Header("Attack")]
    public float attackRange = 1.8f;
    public float attackDamage = 10f;
    [Tooltip("Seconds between attacks.")]
    public float attackCooldown = 1.6f;
    [Tooltip("Delay between starting the swing and the hit landing (time for the player to dodge).")]
    public float attackWindup = 0.45f;

    [Header("When freed")]
    [Tooltip("Where he walks after being freed. Leave empty to use the object named in Home Point Name.")]
    public Transform homePoint;
    [Tooltip("Used when Home Point is empty: the name of an object in the scene to walk to.")]
    public string homePointName = "town square";
    [Tooltip("Disappear once he reaches home (or after Despawn Timeout). Off = he stays in town.")]
    public bool despawnWhenHome = true;
    [Tooltip("If he can't reach home (blocked path), he disappears after this many seconds anyway.")]
    public float despawnTimeout = 40f;
    [Tooltip("Optional: an effect spawned where he disappears (e.g. a holy light burst).")]
    public GameObject despawnEffect;
    [Tooltip("His normal (un-possessed) material. Leave empty to keep the grey one.")]
    public Material freedMaterial;
    [Tooltip("Optional: an NPCChat on him, left disabled, that switches on once he's freed.")]
    public NPCChat chatWhenFreed;

    [Header("Lines (shown on screen, optional)")]
    [Tooltip("Optional on-screen text (e.g. a copy of InteractPrompt). Start it inactive.")]
    public TMP_Text messageText;
    public float messageSeconds = 2.5f;
    public string[] taunts =
    {
        "This flesh is ours, knight!",
        "We are many... and you are one.",
        "Your God is not here!",
    };
    public string[] thanks =
    {
        "I... I can see again. Thank you, sir knight.",
        "The voices are gone... God bless you.",
        "I'm free... I must get home.",
    };

    [Header("Sound (optional)")]
    public AudioClip growlSound;
    public AudioClip hitSound;
    public AudioClip freedSound;
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Animation (works with the knight's StarterAssets controller)")]
    public Animator animator;
    public string speedParameter = "Speed";
    public string motionSpeedParameter = "MotionSpeed";
    public string groundedParameter = "Grounded";
    [Tooltip("Trigger for an attack animation, if his controller has one. Leave empty if not.")]
    public string attackTrigger = "Attack";

    public State CurrentState { get; private set; } = State.Idle;
    public float Health { get; private set; }
    public bool IsFreed => CurrentState == State.Freed;

    /// <summary>How many possessed villagers have been freed this session (for Village Hope later).</summary>
    public static int FreedCount { get; private set; }

    NavMeshAgent agent;
    Transform player;
    PlayerHealth playerHealth;
    PlayerDodge playerDodge;
    Vector3 startPos;
    Quaternion startRot;
    float nextAttackTime;
    bool hasTaunted;
    Coroutine messageRoutine;
    static PossessedVillager messageOwner;
    float freedTime;

    // ---------- Setup ----------

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        if (chatWhenFreed != null) chatWhenFreed.enabled = false;
        Health = maxHealth;
        startPos = transform.position;
        startRot = transform.rotation;
    }

    void Start()
    {
        FindPlayer();
        agent.stoppingDistance = attackRange * 0.8f;
        agent.speed = chaseSpeed;
    }

    void FindPlayer()
    {
        var go = GameObject.FindWithTag(playerTag);
        if (go == null) return;
        player = go.transform;
        playerHealth = go.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null) playerHealth = go.GetComponentInChildren<PlayerHealth>();
        playerDodge = go.GetComponentInParent<PlayerDodge>();
        if (playerDodge == null) playerDodge = go.GetComponentInChildren<PlayerDodge>();
    }

    // ---------- Brain ----------

    void Update()
    {
        if (player == null) { FindPlayer(); if (player == null) return; }
        if (!agent.isOnNavMesh) { Animate(); return; }

        float distance = Vector3.Distance(transform.position, player.position);

        switch (CurrentState)
        {
            case State.Idle:
                agent.isStopped = true;
                if (distance <= detectRange) StartChase();
                break;

            case State.Returning:
                agent.isStopped = false;
                agent.speed = returnSpeed;
                agent.SetDestination(startPos);
                if (distance <= detectRange) StartChase();
                else if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
                {
                    CurrentState = State.Idle;
                    transform.rotation = startRot;
                }
                break;

            case State.Chase:
                if (distance > loseRange) { CurrentState = State.Returning; hasTaunted = false; break; }
                agent.isStopped = false;
                agent.speed = chaseSpeed;
                agent.SetDestination(player.position);
                if (distance <= attackRange && Time.time >= nextAttackTime) StartCoroutine(Attack());
                break;

            case State.Attack:
                FacePlayer();
                break;

            case State.Freed:
                UpdateFreed();
                break;
        }

        Animate();
    }

    void StartChase()
    {
        CurrentState = State.Chase;
        if (!hasTaunted)
        {
            hasTaunted = true;
            if (growlSound != null) AudioSource.PlayClipAtPoint(growlSound, transform.position, volume);
            Say(taunts);
        }
    }

    IEnumerator Attack()
    {
        CurrentState = State.Attack;
        agent.isStopped = true;
        nextAttackTime = Time.time + attackCooldown;

        if (animator != null && !string.IsNullOrEmpty(attackTrigger) && HasParameter(attackTrigger, AnimatorControllerParameterType.Trigger))
            animator.SetTrigger(attackTrigger);

        yield return new WaitForSeconds(attackWindup);

        if (CurrentState == State.Attack && player != null)
        {
            bool inReach = Vector3.Distance(transform.position, player.position) <= attackRange + 0.6f;
            bool dodging = playerDodge != null && playerDodge.IsInvulnerable;
            if (inReach && !dodging && playerHealth != null)
            {
                playerHealth.TakeDamage(attackDamage);
                if (hitSound != null) AudioSource.PlayClipAtPoint(hitSound, player.position, volume);
            }
        }

        yield return new WaitForSeconds(0.3f);
        if (CurrentState == State.Attack) CurrentState = State.Chase;
    }

    void FacePlayer()
    {
        Vector3 look = player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 10f * Time.deltaTime);
    }

    // ---------- Damage (IDamageable) ----------

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (IsFreed || amount <= 0f) return;

        Health = Mathf.Max(0f, Health - amount);
        if (CurrentState == State.Idle || CurrentState == State.Returning) StartChase(); // hit from afar: come get you

        if (Health <= 0f) BeFreed();
    }

    void BeFreed()
    {
        StopAllCoroutines();
        CurrentState = State.Freed;
        FreedCount++;
        gameObject.tag = "Untagged"; // no longer a demon target

        if (freedMaterial != null)
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = freedMaterial;
                r.sharedMaterials = mats;
            }

        if (freedSound != null) AudioSource.PlayClipAtPoint(freedSound, transform.position, volume);
        Say(thanks);

        // Find where home is.
        if (homePoint == null && !string.IsNullOrEmpty(homePointName))
        {
            var home = GameObject.Find(homePointName);
            if (home != null) homePoint = home.transform;
        }

        freedTime = Time.time;
        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.speed = returnSpeed;
            agent.stoppingDistance = 2f;
            if (homePoint != null && NavMesh.SamplePosition(homePoint.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
            else
                Debug.LogWarning($"[PossessedVillager] {name}: no Home Point found (looked for \"{homePointName}\"). " +
                                 "He'll disappear after the timeout instead.");
        }

        if (chatWhenFreed != null) chatWhenFreed.enabled = true;
        Debug.Log($"[PossessedVillager] {name} was freed. Total freed: {FreedCount}");
    }

    void UpdateFreed()
    {
        if (!despawnWhenHome) return;

        bool arrived = agent.isOnNavMesh && agent.hasPath && !agent.pathPending
                       && agent.remainingDistance <= agent.stoppingDistance + 0.3f;
        bool timedOut = Time.time - freedTime > despawnTimeout;
        if (arrived || timedOut) Despawn();
    }

    void Despawn()
    {
        if (despawnEffect != null)
        {
            var fx = Instantiate(despawnEffect, transform.position + Vector3.up, Quaternion.identity);
            Destroy(fx, 5f);
        }
        gameObject.SetActive(false);
        Debug.Log($"[PossessedVillager] {name} made it home.");
    }

    // ---------- Animation ----------

    void Animate()
    {
        if (animator == null) return;
        float speed = agent.isOnNavMesh && !agent.isStopped ? agent.velocity.magnitude : 0f;
        SetFloatIfExists(speedParameter, speed);
        SetFloatIfExists(motionSpeedParameter, 1f);
        if (!string.IsNullOrEmpty(groundedParameter) && HasParameter(groundedParameter, AnimatorControllerParameterType.Bool))
            animator.SetBool(groundedParameter, true);
    }

    void SetFloatIfExists(string param, float value)
    {
        if (!string.IsNullOrEmpty(param) && HasParameter(param, AnimatorControllerParameterType.Float))
            animator.SetFloat(param, value);
    }

    bool HasParameter(string name, AnimatorControllerParameterType type)
    {
        foreach (var p in animator.parameters)
            if (p.name == name && p.type == type) return true;
        return false;
    }

    // The StarterAssets walk/run clips call these; empty receivers stop "no receiver" errors.
    void OnFootstep(AnimationEvent animationEvent) { }
    void OnLand(AnimationEvent animationEvent) { }

    // ---------- On-screen lines ----------

    void Say(string[] lines)
    {
        if (lines == null || lines.Length == 0) return;
        string line = lines[Random.Range(0, lines.Length)];
        if (messageText == null) { Debug.Log($"[{name}] {line}"); return; }

        if (messageOwner != null && messageOwner != this && messageOwner.messageRoutine != null)
            messageOwner.StopCoroutine(messageOwner.messageRoutine);
        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageOwner = this;
        messageRoutine = StartCoroutine(ShowMessage(line));
    }

    IEnumerator ShowMessage(string line)
    {
        messageText.text = line;
        messageText.gameObject.SetActive(true);
        yield return new WaitForSeconds(messageSeconds);
        if (messageOwner == this) messageText.gameObject.SetActive(false);
        messageRoutine = null;
    }

    // ---------- Editor helpers ----------

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
