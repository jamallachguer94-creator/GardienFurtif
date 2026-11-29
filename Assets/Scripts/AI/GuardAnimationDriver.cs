using UnityEngine;
using UnityEngine.AI;

// Plays the guard's character animations from what the guard is doing.
// Put it on the Guard (root) object. The character (with an Animator using GuardAnimator) is a child.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(GuardClassFSM))]
public class GuardAnimationDriver : MonoBehaviour
{
    [Header("Optional (found automatically if empty)")]
    [SerializeField] private Animator animator;

    [Header("Settings")]
    [Tooltip("Hide the old capsule when a character is found.")]
    [SerializeField] private bool hideCapsule = true;
    [Tooltip("How smoothly the Speed value changes (seconds).")]
    [SerializeField] private float speedSmoothing = 0.1f;
    [Tooltip("Look around when standing still during a search.")]
    [SerializeField] private bool lookAroundWhenSearching = true;
    [Tooltip("After catching the thief, the guard stays frozen this long. 0 = forever.")]
    [SerializeField] private float freezeSeconds = 5f;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int SuspiciousHash = Animator.StringToHash("Suspicious");
    private static readonly int CaughtHash = Animator.StringToHash("Caught");

    private NavMeshAgent agent;
    private GuardClassFSM fsm;
    private bool frozen;
    private float frozenTimer;
    private float stillTime;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        fsm = GetComponent<GuardClassFSM>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null)
        {
            Debug.LogWarning($"[GuardAnim] {name}: no character with an Animator found under this guard.", this);
            enabled = false;
            return;
        }

        if (animator.runtimeAnimatorController == null)
            Debug.LogWarning($"[GuardAnim] {name}: the character's Animator has no Controller. Assign GuardAnimator.", this);

        animator.applyRootMotion = false;

        // Put the character's feet on the floor: lower the object that is a DIRECT child of the guard
        // (the character itself, or a holder that contains it). Rotation is left as you set it.
        Transform holder = animator.transform;
        while (holder.parent != null && holder.parent != transform) holder = holder.parent;
        if (holder.parent == transform)
            holder.localPosition = new Vector3(0f, -agent.baseOffset, 0f);

        if (hideCapsule)
        {
            MeshRenderer capsule = GetComponent<MeshRenderer>();
            if (capsule != null) capsule.enabled = false;
        }
    }

    private void OnEnable()
    {
        if (fsm != null) fsm.PlayerCaught += OnCaught;
    }

    private void OnDisable()
    {
        if (fsm != null) fsm.PlayerCaught -= OnCaught;
    }

    private void Update()
    {
        if (frozen)
        {
            agent.isStopped = true;
            if (freezeSeconds > 0f)
            {
                frozenTimer -= Time.deltaTime;
                if (frozenTimer <= 0f)
                {
                    frozen = false;
                    agent.isStopped = false;
                }
            }
        }

        float speed = frozen ? 0f : agent.velocity.magnitude;
        animator.SetFloat(SpeedHash, speed, speedSmoothing, Time.deltaTime);

        // Count how long the guard has been standing still (avoids a flicker when a walk starts).
        if (speed < 0.1f) stillTime += Time.deltaTime;
        else stillTime = 0f;

        bool suspicious = false;
        if (!frozen)
        {
            string state = fsm.CurrentStateName;
            if (state == "Suspicious") suspicious = true;
            else if (lookAroundWhenSearching && state == "Search" && stillTime > 0.4f) suspicious = true;
        }
        animator.SetBool(SuspiciousHash, suspicious);
    }

    private void OnCaught()
    {
        if (frozen) return;
        frozen = true;
        frozenTimer = freezeSeconds;
        animator.SetBool(SuspiciousHash, false);
        animator.SetTrigger(CaughtHash);
        Debug.Log($"[GuardAnim] {name}: caught the player, playing the arrest animation");
    }
}