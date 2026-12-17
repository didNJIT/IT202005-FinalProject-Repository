using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NavMeshAgent))]
public class FidelisCompanion : MonoBehaviour
{
    [Header("Following")]
    [SerializeField] private Transform player;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private float followDistance = 2.5f;
    [SerializeField] private float walkSpeed = 3.5f;
    [SerializeField] private float runDistance = 8f;
    [SerializeField] private float runSpeed = 7f;
    [SerializeField] private float teleportDistance = 30f;

    [Header("Petting (press E near him)")]
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float petDistance = 3.2f;
    [SerializeField] private float petFacingAngle = 50f;
    [SerializeField] private TMP_Text fidelisText;
    [SerializeField] private string promptText = "Press E to pet Fidelis";
    [SerializeField] private float messageSeconds = 2.5f;
    [SerializeField] private AudioClip barkSound;
    [Range(0f, 1f)] [SerializeField] private float barkVolume = 0.8f;
    [SerializeField] private string petTrigger = "";

    [Header("Holy water gift")]
    [SerializeField] private float giftInterval = 60f;
    [SerializeField] private int flasksPerGift = 1;
    [SerializeField] private bool autoGift = false;

    [Header("Animation (fill in what your dog's Animator uses)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string speedParameter = "";
    [SerializeField] private string movingBoolParameter = "";
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string runStateName = "Run";
    [SerializeField] private string petStateName = "";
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