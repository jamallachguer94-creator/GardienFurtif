using System;
using UnityEngine;
using UnityEngine.AI;

// FSM version 2: one class per state (IState).
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(VisionSensor))]
public class GuardClassFSM : MonoBehaviour
{
    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float waitTimeAtPoint = 1.5f;

    [Header("Suspicious (turn toward the noise)")]
    [SerializeField] private float suspiciousDuration = 3f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Chase")]
    [SerializeField] private float chaseSpeed = 4.5f;
    [SerializeField] private float repathInterval = 0.2f;
    [SerializeField] private float catchDistance = 1.2f;

    [Header("Search")]
    [SerializeField] private float searchSpeed = 3f;
    [SerializeField] private int searchPointCount = 3;
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private float waitTimeAtSearchPoint = 1.5f;
    [SerializeField] private float searchTimeout = 10f;

    [Header("Debug (read only)")]
    [SerializeField] private string currentStateName;

    public event Action PlayerCaught; // Jamal's GameManager can subscribe to this

    // ----- Read-only access for the state classes -----
    public NavMeshAgent Agent { get; private set; }
    public VisionSensor Vision { get; private set; }
    public Transform[] PatrolPoints => patrolPoints;
    public float PatrolSpeed => patrolSpeed;
    public float WaitTimeAtPoint => waitTimeAtPoint;
    public float SuspiciousDuration => suspiciousDuration;
    public float TurnSpeed => turnSpeed;
    public float ChaseSpeed => chaseSpeed;
    public float RepathInterval => repathInterval;
    public float CatchDistance => catchDistance;
    public float SearchSpeed => searchSpeed;
    public int SearchPointCount => searchPointCount;
    public float SearchRadius => searchRadius;
    public float WaitTimeAtSearchPoint => waitTimeAtSearchPoint;
    public float SearchTimeout => searchTimeout;

    // ----- Data shared between states -----
    public Vector3 NoisePosition { get; set; }
    public Vector3 SearchCenter { get; set; }
    public int PatrolIndex { get; set; } = -1;

    // ----- The five states -----
    public PatrolState Patrol { get; private set; }
    public SuspiciousState Suspicious { get; private set; }
    public ChaseState Chase { get; private set; }
    public SearchState Search { get; private set; }
    public ReturnState Return { get; private set; }

    private IState current;
    private HearingSensor hearing;

    private void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Vision = GetComponent<VisionSensor>();
        hearing = GetComponent<HearingSensor>();

        Patrol = new PatrolState(this);
        Suspicious = new SuspiciousState(this);
        Chase = new ChaseState(this);
        Search = new SearchState(this);
        Return = new ReturnState(this);
    }

    private void OnEnable()
    {
        if (hearing != null) hearing.NoiseHeard += OnNoiseHeard;
    }

    private void OnDisable()
    {
        if (hearing != null) hearing.NoiseHeard -= OnNoiseHeard;
    }

    private void Start()
    {
        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            Debug.LogError("GuardClassFSM: assign patrol points in the Inspector.", this);
            enabled = false;
            return;
        }

        current = Patrol;
        currentStateName = current.Name;
        Debug.Log($"[FSM-v2] {name}: start in Patrol");
        current.Enter();
    }

    private void Update()
    {
        // Seeing the player beats everything (except being already in Chase).
        if (Vision.IsSeeing && current != Chase)
            ChangeState(Chase, $"saw player at {Vision.LastSeenDistance:F1} m");

        current.Tick();
    }

    // The ONLY place where a state change happens.
    public void ChangeState(IState next, string reason)
    {
        if (next == current) return;
        Debug.Log($"[FSM-v2] {name}: {current.Name} -> {next.Name} | {reason}");
        current.Exit();
        current = next;
        currentStateName = next.Name;
        current.Enter();
    }

    // Called by the HearingSensor when a noise is inside the hearing radius.
    public void OnNoiseHeard(Vector3 position)
    {
        if (current == null || current == Chase) return; // already chasing

        NoisePosition = position;

        if (current == Suspicious)
            Suspicious.RestartTimer();                    // new noise: restart the turn
        else
            ChangeState(Suspicious, $"heard a noise {FlatDistance(transform.position, position):F1} m away");
    }

    public void RaisePlayerCaught()
    {
        PlayerCaught?.Invoke();
    }

    // Test helper: right-click the component header in Play mode.
    [ContextMenu("Test: hear noise at Player")]
    private void TestNoiseAtPlayer()
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) OnNoiseHeard(p.transform.position);
        else Debug.LogWarning("No object tagged Player.");
    }

    // ---------- Helpers used by the states ----------

    public void GoToNextPatrolPoint()
    {
        PatrolIndex = (PatrolIndex + 1) % patrolPoints.Length;
        Agent.SetDestination(patrolPoints[PatrolIndex].position);
    }

    public bool HasArrived()
    {
        return !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance;
    }

    public int FindNearestPatrolPoint()
    {
        int best = 0;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            float sqr = (patrolPoints[i].position - transform.position).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = i; }
        }
        return best;
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}