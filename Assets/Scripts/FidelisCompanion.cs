using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

/// <summary>
/// Fidelis the hound (AI companion).
/// - Follows the knight around using a NavMeshAgent (walks when close, runs to catch up,
///   and reappears next to you if he gets stuck far behind).
/// - Walk up to him, face him and press E to pet him ("Good boy!"). If he's found holy water
///   since the last time (every Gift Interval seconds) and you're missing a flask, he gives you one.
///   (Needs a component on the player that implements IHolyWaterReceiver, e.g. HolyWaterThrower.)
/// - Optional: Auto Gift makes him hand over flasks on his own instead.
///
/// Put this on the dog, together with a NavMeshAgent. The NavMesh must be baked.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class FidelisCompanion : MonoBehaviour
{
    [Header("Following")]
    [Tooltip("Who to follow. Leave empty to find the object tagged Player.")]
    public Transform player;
    public string playerTag = "Player";
    [Tooltip("How close he stays (meters). He stops walking inside this distance.")]
    public float followDistance = 2.5f;
    public float walkSpeed = 3.5f;
    [Tooltip("Farther than this, he runs to catch up.")]
    public float runDistance = 8f;
    public float runSpeed = 7f;
    [Tooltip("Farther than this (stuck or left behind), he reappears near you.")]
    public float teleportDistance = 30f;

    [Header("Petting (press E near him)")]
    public Key interactKey = Key.E;
    [Tooltip("How close you must be to pet him (meters). A bit more than Follow Distance.")]
    public float petDistance = 3.2f;
    [Tooltip("You must be facing him within this angle, so E still works on NPCs and fountains.")]
    public float petFacingAngle = 50f;
    [Tooltip("Optional: on-screen text for \"Press E to pet Fidelis\" and his reactions. Start it inactive.")]
    public TMP_Text fidelisText;
    public string promptText = "Press E to pet Fidelis";
    public float messageSeconds = 2.5f;
    [Tooltip("Optional: a happy bark when petted.")]
    public AudioClip barkSound;
    [Range(0f, 1f)] public float barkVolume = 0.8f;
    [Tooltip("Optional: Animator trigger to play when petted (e.g. a sit or tail-wag). Leave empty if none.")]
    public string petTrigger = "";

    [Header("Holy water gift")]
    [Tooltip("Seconds it takes him to find another flask.")]
    public float giftInterval = 60f;
    public int flasksPerGift = 1;
    [Tooltip("Off: you collect the flask by petting him. On: he gives it to you by himself.")]
    public bool autoGift = false;

    [Header("Animation (fill in what your dog's Animator uses)")]
    public Animator animator;
    [Tooltip("Float parameter set to his current speed (leave empty if your Animator has none).")]
    public string speedParameter = "";
    [Tooltip("Bool parameter set true while moving (leave empty if your Animator has none).")]
    public string movingBoolParameter = "";
    [Tooltip("If the Animator has no parameters: state names to play directly.")]
    public string idleStateName = "Idle";
    public string walkStateName = "Walk";
    [Tooltip("Played when he's running to catch up. Leave empty to use the walk state.")]
    public string runStateName = "Run";
    [Tooltip("Played when you pet him (e.g. a howl or sit). Leave empty for none.")]
    public string petStateName = "";
    [Tooltip("How long the pet animation plays before he goes back to following.")]
    public float petAnimSeconds = 2f;

    /// <summary>Seconds until the next gift (handy for a HUD icon later).</summary>
    public float SecondsUntilGift => Mathf.Max(0f, nextGiftTime - Time.time);

    NavMeshAgent agent;
    IHolyWaterReceiver holyWater;
    float nextGiftTime;
    string currentState = "";
    float petAnimUntil;
    bool warnedNoNavMesh, warnedNoReceiver;
    bool showingMessage;
    Coroutine messageRoutine;

    /// <summary>True when he has a flask ready to give.</summary>
    public bool GiftReady => Time.time >= nextGiftTime;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (fidelisText != null) fidelisText.gameObject.SetActive(false);
    }

    void Start()
    {
        FindPlayer();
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

    // ---------- Following ----------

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

        // Holding still for the pet reaction.
        if (Time.time < petAnimUntil) { agent.isStopped = true; return; }
        agent.isStopped = false;

        float distance = Vector3.Distance(transform.position, player.position);

        // Left far behind or stuck: reappear on the NavMesh just behind the knight.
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

    void Animate()
    {
        if (animator == null) return;
        float speed = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
        bool moving = speed > 0.15f;

        if (!string.IsNullOrEmpty(speedParameter) && HasParameter(speedParameter, AnimatorControllerParameterType.Float))
            animator.SetFloat(speedParameter, speed);

        if (!string.IsNullOrEmpty(movingBoolParameter) && HasParameter(movingBoolParameter, AnimatorControllerParameterType.Bool))
            animator.SetBool(movingBoolParameter, moving);

        // State-name mode (for Animators without parameters): idle / walk / run.
        if (Time.time < petAnimUntil) return; // let the pet reaction play
        string state;
        if (!moving) state = idleStateName;
        else if (speed > walkSpeed + 0.5f && !string.IsNullOrEmpty(runStateName)) state = runStateName;
        else state = walkStateName;

        if (!string.IsNullOrEmpty(state) && state != currentState)
        {
            animator.CrossFade(state, 0.2f);
            currentState = state;
        }
    }

    bool HasParameter(string name, AnimatorControllerParameterType type)
    {
        foreach (var p in animator.parameters)
            if (p.name == name && p.type == type) return true;
        return false;
    }

    // ---------- Petting ----------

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

        // "Press E to pet Fidelis" (unless a reaction message is showing).
        if (fidelisText != null && !showingMessage)
        {
            if (canPet)
            {
                fidelisText.text = promptText;
                if (!fidelisText.gameObject.activeSelf) fidelisText.gameObject.SetActive(true);
            }
            else if (fidelisText.gameObject.activeSelf)
            {
                fidelisText.gameObject.SetActive(false);
            }
        }

        var keyboard = Keyboard.current;
        if (!canPet || keyboard == null || !keyboard[interactKey].wasPressedThisFrame) return;

        Pet();
    }

    void Pet()
    {
        // Turn toward the knight and react.
        Vector3 look = player.position - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        if (barkSound != null) AudioSource.PlayClipAtPoint(barkSound, transform.position, barkVolume);
        if (animator != null && !string.IsNullOrEmpty(petTrigger) && HasParameter(petTrigger, AnimatorControllerParameterType.Trigger))
            animator.SetTrigger(petTrigger);
        if (animator != null && !string.IsNullOrEmpty(petStateName))
        {
            animator.CrossFade(petStateName, 0.15f);
            currentState = petStateName;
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

    // ---------- Holy water gift ----------

    void GiveHolyWater(bool fromPetting)
    {
        if (holyWater == null)
        {
            holyWater = player.GetComponentInChildren<IHolyWaterReceiver>();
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
        }

        // Full? He keeps the flask for later (the timer doesn't restart).
        if (!holyWater.TryAddHolyWater(flasksPerGift))
        {
            if (fromPetting) ShowMessage("Good boy, Fidelis! (Your flasks are already full.)");
            return;
        }

        nextGiftTime = Time.time + giftInterval;
        ShowMessage(fromPetting
            ? "Good boy, Fidelis! He drops a flask of holy water at your feet. (+1)"
            : "Fidelis brought you a flask of holy water! (+1)");
        if (!fromPetting && barkSound != null) AudioSource.PlayClipAtPoint(barkSound, transform.position, barkVolume);
        Debug.Log("[Fidelis] Gave the knight holy water.");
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
