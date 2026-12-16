using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PossessedVillager : MonoBehaviour, IDamageable
{
    public enum State { Idle, Chase, Attack, Returning, Freed }

    [Header("Health")]
    [SerializeField] private float maxHealth = 60f;

    [Header("Senses")]
    [Tooltip("He notices the knight within this distance.")]
    [SerializeField] private float detectRange = 12f;
    [Tooltip("He gives up the chase beyond this distance and goes back to his spot.")]
    [SerializeField] private float loseRange = 22f;
    [SerializeField] private string playerTag = "Player";

    [Header("Movement")]
    [SerializeField] private float chaseSpeed = 3.2f;
    [SerializeField] private float returnSpeed = 2f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float attackDamage = 10f;
    [Tooltip("Seconds between attacks.")]
    [SerializeField] private float attackCooldown = 1.6f;
    [Tooltip("Delay between starting the swing and the hit landing (time for the player to dodge).")]
    [SerializeField] private float attackWindup = 0.45f;

    [Header("When freed")]
    [Tooltip("Where he walks after being freed. Leave empty to use the object named in Home Point Name.")]
    [SerializeField] private Transform homePoint;
    [Tooltip("Used when Home Point is empty: the name of an object in the scene to walk to.")]
    [SerializeField] private string homePointName = "town square";
    [Tooltip("Disappear once he reaches home (or after Despawn Timeout). Off = he stays in town.")]
    [SerializeField] private bool despawnWhenHome = true;
    [Tooltip("If he can't reach home (blocked path), he disappears after this many seconds anyway.")]
    [SerializeField] private float despawnTimeout = 40f;
    [Tooltip("Optional: an effect spawned where he disappears (e.g. a holy light burst).")]
    [SerializeField] private GameObject despawnEffect;
    [Tooltip("His normal (un-possessed) material. Leave empty to keep the grey one.")]
    [SerializeField] private Material freedMaterial;
    [Tooltip("Optional: an NPCChat on him, left disabled, that switches on once he's freed.")]
    [SerializeField] private NPCChat chatWhenFreed;

    [Header("Lines (shown on screen, optional)")]
    [Tooltip("Optional on-screen text (e.g. a copy of InteractPrompt). Start it inactive.")]
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private float messageSeconds = 2.5f;
    [SerializeField] private string[] taunts =
    {
        "This flesh is ours, knight!",
        "We are many... and you are one.",
        "Your God is not here!",
    };
    [SerializeField] private string[] thanks =
    {
        "I... I can see again. Thank you, sir knight.",
        "The voices are gone... God bless you.",
        "I'm free... I must get home.",
    };

    [Header("Sound (optional)")]
    [SerializeField] private AudioClip growlSound;
    [SerializeField] private AudioClip hitSound;
    [SerializeField] private AudioClip freedSound;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    [Header("Animation (works with the knight's StarterAssets controller)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string speedParameter = "Speed";
    [SerializeField] private string motionSpeedParameter = "MotionSpeed";
    [SerializeField] private string groundedParameter = "Grounded";
    [Tooltip("Trigger for an attack animation, if his controller has one. Leave empty if not.")]
    [SerializeField] private string attackTrigger = "Attack";

    public State CurrentState { get; private set; } = State.Idle;
    public float Health { get; private set; }
    public bool IsFreed => CurrentState == State.Freed;
    public static int FreedCount { get; private set; }

    private static PossessedVillager messageOwner;

    private NavMeshAgent agent;
    private Transform player;
    private PlayerHealth playerHealth;
    private PlayerDodge playerDodge;
    private Vector3 startPos;
    private Quaternion startRot;
    private float nextAttackTime;
    private bool hasTaunted;
    private float freedTime;
    private Coroutine messageRoutine;

    private bool hasSpeedParam, hasMotionSpeedParam, hasGroundedParam, hasAttackTrigger;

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
        CheckAnimatorParameters();
        agent.stoppingDistance = attackRange * 0.8f;
        agent.speed = chaseSpeed;
    }

    void OnDisable()
    {
        if (messageOwner != this) return;
        if (messageText != null) messageText.gameObject.SetActive(false);
        messageOwner = null;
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
                if (distance <= detectRange) StartChase();
                else if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
                {
                    CurrentState = State.Idle;
                    transform.rotation = startRot;
                }
                break;

            case State.Chase:
                if (distance > loseRange) { StartReturning(); break; }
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
        if (hasTaunted) return;

        hasTaunted = true;
        if (growlSound != null) AudioSource.PlayClipAtPoint(growlSound, transform.position, volume);
        Say(taunts);
    }

    void StartReturning()
    {
        CurrentState = State.Returning;
        hasTaunted = false;
        agent.isStopped = false;
        agent.speed = returnSpeed;
        agent.SetDestination(startPos);
    }

    IEnumerator Attack()
    {
        CurrentState = State.Attack;
        agent.isStopped = true;
        nextAttackTime = Time.time + attackCooldown;

        if (hasAttackTrigger) animator.SetTrigger(attackTrigger);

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

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (IsFreed || amount <= 0f) return;

        Health = Mathf.Max(0f, Health - amount);
        if (CurrentState == State.Idle || CurrentState == State.Returning) StartChase();

        if (Health <= 0f) BeFreed();
    }

    void BeFreed()
    {
        StopAllCoroutines();
        CurrentState = State.Freed;
        FreedCount++;
        gameObject.tag = "Untagged";
        freedTime = Time.time;

        if (freedMaterial != null) ApplyFreedMaterial();
        if (freedSound != null) AudioSource.PlayClipAtPoint(freedSound, transform.position, volume);
        Say(thanks);

        WalkHome();

        if (chatWhenFreed != null) chatWhenFreed.enabled = true;
        Debug.Log($"[PossessedVillager] {name} was freed. Total freed: {FreedCount}");
    }

    void ApplyFreedMaterial()
    {
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = freedMaterial;
            r.sharedMaterials = mats;
        }
    }

    void WalkHome()
    {
        if (homePoint == null && !string.IsNullOrEmpty(homePointName))
        {
            var home = GameObject.Find(homePointName);
            if (home != null) homePoint = home.transform;
        }

        if (!agent.isOnNavMesh) return;

        agent.isStopped = false;
        agent.speed = returnSpeed;
        agent.stoppingDistance = 2f;

        if (homePoint != null && NavMesh.SamplePosition(homePoint.position, out NavMeshHit hit, 10f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);
        else
            Debug.LogWarning($"[PossessedVillager] {name}: no Home Point found (looked for \"{homePointName}\"). " +
                             "He'll disappear after the timeout instead.");
    }

    void UpdateFreed()
    {
        if (!despawnWhenHome) return;

        bool arrived = agent.hasPath && !agent.pathPending
                       && agent.remainingDistance <= agent.stoppingDistance + 0.3f;
        bool timedOut = Time.time - freedTime > despawnTimeout;
        if (arrived || timedOut) Despawn();
    }

    void Despawn()
    {
        if (despawnEffect != null)
            Destroy(Instantiate(despawnEffect, transform.position + Vector3.up, Quaternion.identity), 5f);

        gameObject.SetActive(false);
        Debug.Log($"[PossessedVillager] {name} made it home.");
    }

    void CheckAnimatorParameters()
    {
        if (animator == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.name == speedParameter && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
            if (p.name == motionSpeedParameter && p.type == AnimatorControllerParameterType.Float) hasMotionSpeedParam = true;
            if (p.name == groundedParameter && p.type == AnimatorControllerParameterType.Bool) hasGroundedParam = true;
            if (p.name == attackTrigger && p.type == AnimatorControllerParameterType.Trigger) hasAttackTrigger = true;
        }
    }

    void Animate()
    {
        if (animator == null) return;

        float speed = agent.isOnNavMesh && !agent.isStopped ? agent.velocity.magnitude : 0f;
        if (hasSpeedParam) animator.SetFloat(speedParameter, speed);
        if (hasMotionSpeedParam) animator.SetFloat(motionSpeedParameter, 1f);
        if (hasGroundedParam) animator.SetBool(groundedParameter, true);
    }

    void OnFootstep(AnimationEvent animationEvent) { }
    void OnLand(AnimationEvent animationEvent) { }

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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}