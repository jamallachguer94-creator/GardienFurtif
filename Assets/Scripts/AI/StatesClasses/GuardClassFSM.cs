using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// FSM version 2: one class per state (IState).
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(VisionSensor))]
public class GuardClassFSM : MonoBehaviour
{
    [Header("Patrol")]
    [Tooltip("Parent object whose children are the waypoints, in order (easiest way).")]
    [SerializeField] private Transform patrolRoute;
    [Tooltip("Optional: waypoints one by one. Used only if Patrol Route is empty.")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float waitTimeAtPoint = 1.5f;

    [Header("Suspicious (noise or uncertain visual contact)")]
    [SerializeField] private float suspiciousDuration = 3f;
    [Tooltip("Visual exposure required before a guard becomes suspicious. Full identification takes longer in VisionSensor.")]
    [SerializeField, Range(0.01f, 0.9f)] private float suspiciousDetectionThreshold = 0.2f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Chase")]
    [SerializeField] private float chaseSpeed = 4.5f;
    [SerializeField] private float repathInterval = 0.2f;
    [SerializeField] private float catchDistance = 1.2f;
    [Tooltip("Prevents a guard from catching the player through another floor.")]
    [SerializeField, Min(0.1f)] private float maxVerticalCatchDistance = 1.4f;

    [Header("Search")]
    [SerializeField] private float searchSpeed = 3f;
    [SerializeField] private int searchPointCount = 3;
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private float waitTimeAtSearchPoint = 1.5f;
    [SerializeField] private float searchTimeout = 10f;
    [Tooltip("While searching, a new alert closer than this (metres) to the current search center is ignored.")]
    [SerializeField] private float alertIgnoreRadius = 2f;

    [Header("Debug (read only)")]
    [SerializeField] private string currentStateName;

    public event Action PlayerCaught; // Jamal's GameManager can subscribe to this
    public string CurrentStateName => currentStateName;    // ----- Read-only access for the state classes -----
    public NavMeshAgent Agent { get; private set; }
    public VisionSensor Vision { get; private set; }
    public Transform[] PatrolPoints => patrolPoints;
    public float PatrolSpeed => patrolSpeed;
    public float WaitTimeAtPoint => waitTimeAtPoint;
    public float SuspiciousDuration => suspiciousDuration;
    public float SuspiciousDetectionThreshold => suspiciousDetectionThreshold;
    public float TurnSpeed => turnSpeed;
    public float ChaseSpeed => chaseSpeed;
    public float RepathInterval => repathInterval;
    public float CatchDistance => catchDistance;
    public float MaxVerticalCatchDistance => maxVerticalCatchDistance;
    public float SearchSpeed => searchSpeed;
    public int SearchPointCount => searchPointCount;
    public float SearchRadius => searchRadius;
    public float WaitTimeAtSearchPoint => waitTimeAtSearchPoint;
    public float SearchTimeout => searchTimeout;

    // ----- Data shared between states -----
    public Vector3 NoisePosition { get; set; }
    public Vector3 SearchCenter { get; set; }
    public int PatrolIndex { get; set; } = -1;
    public bool GoToCenterFirst { get; set; } // true when the search starts from an alert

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

        // Different priorities so guards can push past each other instead of blocking.
        Agent.avoidancePriority = UnityEngine.Random.Range(30, 70);

        Patrol = new PatrolState(this);
        Suspicious = new SuspiciousState(this);
        Chase = new ChaseState(this);
        Search = new SearchState(this);
        Return = new ReturnState(this);
    }

    private void OnEnable()
    {
        if (hearing != null) hearing.NoiseHeard += OnNoiseHeard;
        AlertManager.AlertRaised += OnAlertReceived;
    }

    private void OnDisable()
    {
        if (hearing != null) hearing.NoiseHeard -= OnNoiseHeard;
        AlertManager.AlertRaised -= OnAlertReceived;
    }

    private void Start()
    {
        // Build the waypoint list from the route's children, if a route is assigned.
        if (patrolRoute != null)
        {
            patrolPoints = new Transform[patrolRoute.childCount];
            for (int i = 0; i < patrolPoints.Length; i++)
                patrolPoints[i] = patrolRoute.GetChild(i);
        }

        if (patrolPoints != null)
        {
            List<Transform> validPoints = new List<Transform>(patrolPoints.Length);
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                if (patrolPoints[i] != null)
                    validPoints.Add(patrolPoints[i]);
            }
            patrolPoints = validPoints.ToArray();
        }

        if (patrolPoints == null || patrolPoints.Length == 0)
        {
            Debug.LogError($"GuardClassFSM on {name}: assign a Patrol Route (or Patrol Points).", this);
            enabled = false;
            return;
        }

        current = Patrol;
        currentStateName = current.Name;
        Debug.Log($"[FSM-v2] {name}: start in Patrol ({patrolPoints.Length} waypoints)");
        current.Enter();
    }

    private void Update()
    {
        // Seeing the player beats everything (except being already in Chase).
        if (Vision.IsSeeing && current != Chase)
        {
            ChangeState(Chase, $"identified player at {Vision.LastSeenDistance:F1} m");
            AlertManager.Report(Vision.LastSeenPosition, gameObject); // tell the other guards
        }
        else if (current != Chase && current != Suspicious && !Vision.IsSeeing &&
                 Vision.DetectionProgress >= suspiciousDetectionThreshold)
        {
            NoisePosition = Vision.LastSeenPosition;
            ChangeState(Suspicious, $"noticed movement ({Vision.DetectionProgress:P0} visual awareness)");
        }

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

    // Called when ANOTHER guard (or the operator) reports the player.
    private void OnAlertReceived(Vector3 position, GameObject source)
    {
        if (current == null || source == gameObject || current == Chase) return;

        // Already searching around this same spot: ignore the repeat, don't restart the search.
        // (3D distance, so an alert on another floor at the same x,z is NOT ignored.)
        if (current == Search && Vector3.Distance(position, SearchCenter) < alertIgnoreRadius)
            return;

        string who = source != null ? source.name : "unknown";
        SearchCenter = position;
        GoToCenterFirst = true;

        if (current == Search)
        {
            Debug.Log($"[FSM-v2] {name}: new alert from {who} at a different place, restarting search");
            Search.Enter();
        }
        else
        {
            ChangeState(Search, $"alert from {who}");
        }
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
        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        PatrolIndex = (PatrolIndex + 1) % patrolPoints.Length;
        if (Agent == null || !Agent.enabled || !Agent.isOnNavMesh)
        {
            Debug.LogWarning($"[GuardClassFSM] {name}: cannot follow patrol route because its NavMeshAgent is not on a NavMesh.", this);
            return;
        }

        if (!Agent.SetDestination(patrolPoints[PatrolIndex].position))
        {
            Debug.LogWarning($"[GuardClassFSM] {name}: NavMeshAgent rejected patrol destination {patrolPoints[PatrolIndex].name}.", this);
            return;
        }

        Debug.Log($"[FSM-v2] {name}: going to patrol point {PatrolIndex + 1}/{patrolPoints.Length} (floor y={patrolPoints[PatrolIndex].position.y:F1})");
    }

    public bool HasArrived()
    {
        if (Agent == null || !Agent.enabled || !Agent.isOnNavMesh || Agent.pathPending)
            return false;

        if (Agent.hasPath && Agent.pathStatus == NavMeshPathStatus.PathInvalid)
            return false;

        return Agent.remainingDistance <= Mathf.Max(Agent.stoppingDistance, 0.05f);
    }

    public bool IsWithinCatchRange(Vector3 targetPosition)
    {
        float verticalDistance = Mathf.Abs(transform.position.y - targetPosition.y);
        return verticalDistance <= maxVerticalCatchDistance &&
               FlatDistance(transform.position, targetPosition) <= catchDistance;
    }

    public int FindNearestPatrolPoint()
    {
        int best = -1;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < patrolPoints.Length; i++)
        {
            if (patrolPoints[i] == null)
                continue;

            float sqr = (patrolPoints[i].position - transform.position).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = i; }
        }
        return best >= 0 ? best : 0;
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}