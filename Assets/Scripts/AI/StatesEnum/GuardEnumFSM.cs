using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// FSM version 1: enum + switch.
// States: Patrol, Suspicious, Chase, Search, Return.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(VisionSensor))]
public class GuardEnumFSM : MonoBehaviour
{
    public enum GuardState { Patrol, Suspicious, Chase, Search, Return }

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float waitTimeAtPoint = 1.5f;

    [Header("Suspicious (noise or uncertain visual contact)")]
    [SerializeField] private float suspiciousDuration = 3f;
    [Tooltip("Visual exposure required before a guard becomes suspicious.")]
    [SerializeField, Range(0.01f, 0.9f)] private float suspiciousDetectionThreshold = 0.2f;
    [SerializeField] private float turnSpeed = 180f; // degrees per second

    [Header("Chase")]
    [SerializeField] private float chaseSpeed = 4.5f;
    [SerializeField] private float repathInterval = 0.2f;
    [SerializeField] private float catchDistance = 1.2f;

    [Header("Search")]
    [SerializeField] private float searchSpeed = 3f;
    [SerializeField] private int searchPointCount = 3;
    [SerializeField] private float searchRadius = 6f;
    [SerializeField] private float waitTimeAtSearchPoint = 1.5f;
    [SerializeField] private float searchTimeout = 10f; // back to patrol after 10 s without contact

    [Header("Debug (read only)")]
    [SerializeField] private GuardState currentState;

    public GuardState CurrentState => currentState;
    public event Action PlayerCaught; // Jamal's GameManager can subscribe to this

    private NavMeshAgent agent;
    private VisionSensor vision;
    private HearingSensor hearing;

    // Patrol
    private int patrolIndex = -1;
    private bool patrolWaiting;
    private float patrolWaitTimer;

    // Suspicious
    private Vector3 noisePosition;
    private float suspiciousTimer;

    // Chase
    private float repathTimer;
    private bool caughtRaised;

    // Search
    private Vector3 searchCenter;
    private readonly List<Vector3> searchPoints = new List<Vector3>();
    private int searchIndex;
    private bool searchWaiting;
    private float searchWaitTimer;
    private float searchTimer;

    // Return
    private int returnIndex;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        vision = GetComponent<VisionSensor>();
        hearing = GetComponent<HearingSensor>();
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
            Debug.LogError("GuardEnumFSM: assign patrol points in the Inspector.", this);
            enabled = false;
            return;
        }

        currentState = GuardState.Patrol;
        agent.isStopped = false;
        agent.speed = patrolSpeed;
        patrolWaiting = false;
        GoToNextPatrolPoint();
        Debug.Log($"[FSM] {name}: start in Patrol");
    }

    private void Update()
    {
        // Seeing the player beats everything (except being already in Chase).
        if (vision.IsSeeing && currentState != GuardState.Chase)
            ChangeState(GuardState.Chase, $"identified player at {vision.LastSeenDistance:F1} m");
        else if (currentState != GuardState.Chase && currentState != GuardState.Suspicious && !vision.IsSeeing &&
                 vision.DetectionProgress >= suspiciousDetectionThreshold)
        {
            noisePosition = vision.LastSeenPosition;
            ChangeState(GuardState.Suspicious,
                $"noticed movement ({vision.DetectionProgress:P0} visual awareness)");
        }

        switch (currentState)
        {
            case GuardState.Patrol:     UpdatePatrol();     break;
            case GuardState.Suspicious: UpdateSuspicious(); break;
            case GuardState.Chase:      UpdateChase();      break;
            case GuardState.Search:     UpdateSearch();     break;
            case GuardState.Return:     UpdateReturn();     break;
        }
    }

    // ---------- Transitions ----------

    private void ChangeState(GuardState newState, string reason)
    {
        if (newState == currentState) return;
        Debug.Log($"[FSM] {name}: {currentState} -> {newState} | {reason}");
        currentState = newState;
        EnterState(newState);
    }

    private void EnterState(GuardState state)
    {
        switch (state)
        {
            case GuardState.Patrol:
                agent.isStopped = false;
                agent.speed = patrolSpeed;
                patrolWaiting = true;            // pause briefly, then go to the next point
                patrolWaitTimer = waitTimeAtPoint;
                break;

            case GuardState.Suspicious:
                agent.isStopped = true;          // stand still and turn
                suspiciousTimer = 0f;
                break;

            case GuardState.Chase:
                agent.isStopped = false;
                agent.speed = chaseSpeed;
                repathTimer = 0f;
                caughtRaised = false;
                break;

            case GuardState.Search:
                agent.isStopped = false;
                agent.speed = searchSpeed;
                searchTimer = 0f;
                searchIndex = 0;
                searchWaiting = false;
                GenerateSearchPoints();
                if (searchPoints.Count > 0) agent.SetDestination(searchPoints[0]);
                break;

            case GuardState.Return:
                agent.isStopped = false;
                agent.speed = patrolSpeed;
                returnIndex = FindNearestPatrolPoint();
                agent.SetDestination(patrolPoints[returnIndex].position);
                Debug.Log($"[FSM] {name}: returning to patrol point {returnIndex}");
                break;
        }
    }

    // ---------- Per-state updates ----------

    private void UpdatePatrol()
    {
        if (patrolWaiting)
        {
            patrolWaitTimer -= Time.deltaTime;
            if (patrolWaitTimer <= 0f)
            {
                patrolWaiting = false;
                GoToNextPatrolPoint();
            }
            return;
        }

        if (HasArrived())
        {
            patrolWaiting = true;
            patrolWaitTimer = waitTimeAtPoint;
        }
    }

    private void UpdateSuspicious()
    {
        // Turn toward the noise.
        Vector3 dir = noisePosition - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        suspiciousTimer += Time.deltaTime;
        if (suspiciousTimer >= suspiciousDuration)
        {
            searchCenter = noisePosition;
            ChangeState(GuardState.Search, "nothing seen after turning toward the noise");
        }
    }

    private void UpdateChase()
    {
        if (!vision.IsSeeing && !caughtRaised)
        {
            searchCenter = vision.LastSeenPosition;
            ChangeState(GuardState.Search, $"lost sight of the player (last seen {vision.LastSeenDistance:F1} m away)");
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = repathInterval;
            agent.SetDestination(vision.LastSeenPosition);
        }

        if (!caughtRaised && FlatDistance(transform.position, vision.LastSeenPosition) <= catchDistance)
        {
            caughtRaised = true;
            Debug.Log($"[FSM] {name}: player caught!");
            PlayerCaught?.Invoke();
        }
    }

    private void UpdateSearch()
    {
        searchTimer += Time.deltaTime;
        if (searchTimer >= searchTimeout)
        {
            ChangeState(GuardState.Return, $"no contact for {searchTimeout:F0} s");
            return;
        }

        if (searchIndex >= searchPoints.Count) return; // all points checked, wait for the timeout

        if (searchWaiting)
        {
            searchWaitTimer -= Time.deltaTime;
            if (searchWaitTimer <= 0f)
            {
                searchWaiting = false;
                searchIndex++;
                if (searchIndex < searchPoints.Count)
                    agent.SetDestination(searchPoints[searchIndex]);
            }
        }
        else if (HasArrived())
        {
            searchWaiting = true;
            searchWaitTimer = waitTimeAtSearchPoint;
            Debug.Log($"[FSM] {name}: checked search point {searchIndex + 1}/{searchPoints.Count}");
        }
    }

    private void UpdateReturn()
    {
        if (HasArrived())
        {
            patrolIndex = returnIndex;
            ChangeState(GuardState.Patrol, "back on the patrol route");
        }
    }

    // ---------- Input from other systems ----------

    // Called by the HearingSensor when a noise is inside the hearing radius.
    public void OnNoiseHeard(Vector3 position)
    {
        if (currentState == GuardState.Chase) return; // already chasing

        noisePosition = position;
        float d = FlatDistance(transform.position, position);

        if (currentState == GuardState.Suspicious)
            suspiciousTimer = 0f;                     // new noise: restart the turn
        else
            ChangeState(GuardState.Suspicious, $"heard a noise {d:F1} m away");
    }

    // Test helper: right-click the component header in Play mode.
    [ContextMenu("Test: hear noise at Player")]
    private void TestNoiseAtPlayer()
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null) OnNoiseHeard(p.transform.position);
        else Debug.LogWarning("No object tagged Player.");
    }

    // ---------- Helpers ----------

    private void GoToNextPatrolPoint()
    {
        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        agent.SetDestination(patrolPoints[patrolIndex].position);
    }

    private bool HasArrived()
    {
        return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance;
    }

    private int FindNearestPatrolPoint()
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

    // Picks N random points around the last known position, snapped onto the NavMesh.
    private void GenerateSearchPoints()
    {
        searchPoints.Clear();
        NavMeshPath path = new NavMeshPath();

        for (int i = 0; i < searchPointCount; i++)
        {
            for (int attempt = 0; attempt < 15; attempt++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * searchRadius;
                Vector3 candidate = searchCenter + new Vector3(r.x, 0f, r.y);

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete)
                {
                    searchPoints.Add(hit.position);
                    break;
                }
            }
        }

        Debug.Log($"[FSM] {name}: search points generated: {searchPoints.Count}/{searchPointCount} around {searchCenter}");
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }
}