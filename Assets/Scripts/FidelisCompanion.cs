using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NavMeshAgent))]
public class FidelisCompanion : MonoBehaviour
{
    [Header("Following")]
    [Tooltip("Who to follow. Leave empty to find the object tagged Player.")]
    [SerializeField] private Transform player;
    [SerializeField] private string playerTag = "Player";
    [Tooltip("How close he stays (meters). He stops walking inside this distance.")]
    [SerializeField] private float followDistance = 2.5f;
    [SerializeField] private float walkSpeed = 3.5f;
    [Tooltip("Farther than this, he runs to catch up.")]
    [SerializeField] private float runDistance = 8f;
    [SerializeField] private float runSpeed = 7f;
    [Tooltip("Farther than this (stuck or left behind), he reappears near you.")]
    [SerializeField] private float teleportDistance = 30f;

    [Header("Petting (press E near him)")]
    [SerializeField] private Key interactKey = Key.E;
    [Tooltip("How close you must be to pet him (meters). A bit more than Follow Distance.")]
    [SerializeField] private float petDistance = 3.2f;
    [Tooltip("You must be facing him within this angle, so E still works on NPCs and fountains.")]
    [SerializeField] private float petFacingAngle = 50f;
    [Tooltip("Optional: on-screen text for \"Press E to pet Fidelis\" and his reactions. Start it inactive.")]
    [SerializeField] private TMP_Text fidelisText;
    [SerializeField] private string promptText = "Press E to pet Fidelis";
    [SerializeField] private float messageSeconds = 2.5f;
    [Tooltip("Optional: a happy bark when petted.")]
    [SerializeField] private AudioClip barkSound;
    [Range(0f, 1f)] [SerializeField] private float barkVolume = 0.8f;
    [Tooltip("Optional: Animator trigger to play when petted (e.g. a sit or tail-wag). Leave empty if none.")]
    [SerializeField] private string petTrigger = "";

    [Header("Holy water gift")]
    [Tooltip("Seconds it takes him to find another flask.")]
    [SerializeField] private float giftInterval = 60f;
    [SerializeField] private int flasksPerGift = 1;
    [Tooltip("Off: you collect the flask by petting him. On: he gives it to you by himself.")]
    [SerializeField] private bool autoGift = false;

    [Header("Animation (fill in what your dog's Animator uses)")]
    [SerializeField] private Animator animator;
    [Tooltip("Float parameter set to his current speed (leave empty if your Animator has none).")]
    [SerializeField] private string speedParameter = "";
    [Tooltip("Bool parameter set true while moving (leave empty if your Animator has none).")]
    [SerializeField] private string movingBoolParameter = "";
    [Tooltip("If the Animator has no parameters: state names to play directly.")]
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [Tooltip("Played when he's running to catch up. Leave empty to use the walk state.")]
    [SerializeField] private string runStateName = "Run";
    [Tooltip("Played when you pet him (e.g. a howl or sit). Leave empty for none.")]
    [SerializeField] private string petStateName = "";
    [Tooltip("How long the pet animation plays before he goes back to following.")]
    [SerializeField] private float petAnimSeconds = 2f;

    public float SecondsUntilGift => Mathf.Max(0f, nextGiftTime - Time.time);
    public bool GiftReady => Time.time >= nextGiftTime;

    private const float MovingThreshold = 0.15f;

    private NavMeshAgent agent;
    private IHolyWaterReceiver holyWater;
    private float nextGiftTime;
    private string currentState = "";
    private float petAnimUntil;
    private bool warnedNoNavMesh, warnedNoReceiver;
    private bool showingMessage;
    private Coroutine messageRoutine;

    private bool hasSpeedParam, hasMovingParam, hasPetTrigger;

    private bool IsPetAnimPlaying => Time.time < petAnimUntil;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (fidelisText != null) fidelisText.gameObject.SetActive(false);
    }

    void Start()
    {
        FindPlayer();
        CheckAnimatorParameters();
        agent.stoppingDistance = followDistance;
        agent.speed = walkSpeed;
        nextGiftTime = Time.time + giftInterval;
    }

    void FindPlayer()
    {
        if (player == null)
        {
            var go = GameObject.FindWithTag(playerTag);
            if (go != null) player = go.transform;
        }
        if (player != null && holyWater == null)
            holyWater = player.GetComponentInChildren<IHolyWaterReceiver>();
    }

    void Update()
    {
        if (player == null) { FindPlayer(); if (player == null) return; }

        Follow();
        Animate();
        HandlePetting();
        if (autoGift && GiftReady) GiveHolyWater(false);
    }

    void Follow()
    {
        if (!agent.isOnNavMesh)
        {
            if (!warnedNoNavMesh)
            {
                warnedNoNavMesh = true;
                Debug.LogWarning("[Fidelis] Not on a NavMesh. Bake the NavMesh (AI Navigation > NavMeshSurface > Bake) " +
                                 "and place him on walkable ground.");
            }
            return;
        }

        agent.isStopped = IsPetAnimPlaying;
        if (IsPetAnimPlaying) return;

        float distance = Vector3.Distance(transform.position, player.position);

        if (distance > teleportDistance)
        {
            Vector3 spot = player.position - player.forward * followDistance;
            if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                agent.Warp(hit.position);
            return;
        }

        agent.speed = distance > runDistance ? runSpeed : walkSpeed;
        agent.SetDestination(player.position);
    }

    void CheckAnimatorParameters()
    {
        if (animator == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.name == speedParameter && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
            if (p.name == movingBoolParameter && p.type == AnimatorControllerParameterType.Bool) hasMovingParam = true;
            if (p.name == petTrigger && p.type == AnimatorControllerParameterType.Trigger) hasPetTrigger = true;
        }
    }

    void Animate()
    {
        if (animator == null) return;

        float speed = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
        bool moving = speed > MovingThreshold;

        if (hasSpeedParam) animator.SetFloat(speedParameter, speed);
        if (hasMovingParam) animator.SetBool(movingBoolParameter, moving);

        if (IsPetAnimPlaying) return;

        string state;
        if (!moving) state = idleStateName;
        else if (speed > walkSpeed + 0.5f && !string.IsNullOrEmpty(runStateName)) state = runStateName;
        else state = walkStateName;

        PlayState(state, 0.2f);
    }

    void PlayState(string state, float fade)
    {
        if (string.IsNullOrEmpty(state) || state == currentState) return;
        if (!animator.HasState(0, Animator.StringToHash(state))) return;

        animator.CrossFade(state, fade);
        currentState = state;
    }

    bool PlayerCanPet()
    {
        if (NPCChat.IsChatting || Time.timeScale == 0f) return false;

        Vector3 toDog = transform.position - player.position;
        toDog.y = 0f;
        if (toDog.magnitude > petDistance) return false;

        Vector3 facing = player.forward;
        facing.y = 0f;
        return Vector3.Angle(facing, toDog) <= petFacingAngle;
    }

    void HandlePetting()
    {
        bool canPet = PlayerCanPet();

        if (fidelisText != null && !showingMessage)
        {
            if (canPet) fidelisText.text = promptText;
            if (fidelisText.gameObject.activeSelf != canPet) fidelisText.gameObject.SetActive(canPet);
        }

        var keyboard = Keyboard.current;
        if (canPet && keyboard != null && keyboard[interactKey].wasPressedThisFrame) Pet();
    }

    void Pet()
    {
        Vector3 look = player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);

        if (barkSound != null) AudioSource.PlayClipAtPoint(barkSound, transform.position, barkVolume);
        if (hasPetTrigger) animator.SetTrigger(petTrigger);
        if (animator != null && !string.IsNullOrEmpty(petStateName))
        {
            currentState = "";
            PlayState(petStateName, 0.15f);
            petAnimUntil = Time.time + petAnimSeconds;
        }

        if (autoGift || !GiftReady)
        {
            int seconds = Mathf.CeilToInt(SecondsUntilGift);
            ShowMessage(autoGift || seconds <= 0
                ? "Good boy, Fidelis!"
                : $"Good boy, Fidelis! He's still sniffing out more holy water... ({seconds}s)");
            return;
        }

        GiveHolyWater(true);
    }

    void GiveHolyWater(bool fromPetting)
    {
        if (holyWater == null) holyWater = player.GetComponentInChildren<IHolyWaterReceiver>();
        if (holyWater == null)
        {
            if (!warnedNoReceiver)
            {
                warnedNoReceiver = true;
                Debug.LogWarning("[Fidelis] No IHolyWaterReceiver on the player. Add TryAddHolyWater to the Holy Water Thrower.");
            }
            if (fromPetting) ShowMessage("Good boy, Fidelis!");
            return;
        }

        if (!holyWater.TryAddHolyWater(flasksPerGift))
        {
            if (fromPetting) ShowMessage("Good boy, Fidelis! (Your flasks are already full.)");
            return;
        }

        nextGiftTime = Time.time + giftInterval;
        ShowMessage(fromPetting
            ? $"Good boy, Fidelis! He drops holy water at your feet. (+{flasksPerGift})"
            : $"Fidelis brought you holy water! (+{flasksPerGift})");
        if (!fromPetting && barkSound != null) AudioSource.PlayClipAtPoint(barkSound, transform.position, barkVolume);
    }

    void ShowMessage(string text)
    {
        if (fidelisText == null) { Debug.Log("[Fidelis] " + text); return; }
        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(MessageRoutine(text));
    }

    IEnumerator MessageRoutine(string text)
    {
        showingMessage = true;
        fidelisText.text = text;
        fidelisText.gameObject.SetActive(true);
        yield return new WaitForSeconds(messageSeconds);
        showingMessage = false;
        fidelisText.gameObject.SetActive(false);
    }
}