using UnityEngine;
using UnityEngine.AI;

// Fixed worker inside the server room. Walks between work points (all INSIDE the room),
// never leaves, never chases. If he sees the thief he stops, looks at him and calls the guards.
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(VisionSensor))]
public class ServerRoomOperator : MonoBehaviour
{
    [Header("Work points (children of this parent, all inside the room)")]
    [SerializeField] private Transform workPointsParent;
    [SerializeField] private bool randomOrder = false;
    [SerializeField] private float walkSpeed = 1.4f;
    [SerializeField] private float waitMin = 3f;
    [SerializeField] private float waitMax = 3f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Alarm")]
    [SerializeField] private float reportInterval = 5f;
    [SerializeField] private float calmDownTime = 4f;

    [Header("Character (optional, found in children if empty)")]
    [SerializeField] private Animator animator;

    public string currentStateName = "Working"; // debug only

    private enum OperatorState { Working, Alarmed }

    private NavMeshAgent agent;
    private VisionSensor vision;
    private Transform[] workPoints;
    private Vector3[] destinations;
    private OperatorState state = OperatorState.Working;
    private int currentIndex = -1;
    private bool waiting = true;
    private float waitUntil;
    private float lastSeenTime;
    private float nextReportTime;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        vision = GetComponent<VisionSensor>();
        agent.speed = walkSpeed;
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        if (workPointsParent == null || workPointsParent.childCount == 0)
        {
            Debug.LogError($"[Operator] {name}: no work points assigned!");
            enabled = false;
            return;
        }

        int count = workPointsParent.childCount;
        workPoints = new Transform[count];
        destinations = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            workPoints[i] = workPointsParent.GetChild(i);

            if (NavMesh.SamplePosition(workPoints[i].position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                destinations[i] = hit.position;
            }
            else
            {
                destinations[i] = workPoints[i].position;
                Debug.LogWarning($"[Operator] {name}: work point {workPoints[i].name} is NOT on the NavMesh, move it onto the blue area");
            }
        }

        Debug.Log($"[Operator] {name}: start working ({count} work points)");
        waitUntil = Time.time;
    }

    private void Update()
    {
        UpdateAnimator();

        if (vision.IsSeeing)
        {
            if (state != OperatorState.Alarmed) EnterAlarmed();
            lastSeenTime = Time.time;
            FaceTarget(vision.LastSeenPosition);

            if (Time.time >= nextReportTime)
            {
                AlertManager.Report(vision.LastSeenPosition, gameObject);
                nextReportTime = Time.time + reportInterval;
            }
            return;
        }

        if (state == OperatorState.Alarmed)
        {
            FaceTarget(vision.LastSeenPosition);
            if (Time.time - lastSeenTime >= calmDownTime) BackToWork();
            return;
        }

        Work();
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;
        animator.SetFloat("Speed", agent.velocity.magnitude);
        animator.SetBool("Working", state == OperatorState.Working && waiting);
        animator.SetBool("Alarmed", state == OperatorState.Alarmed);
    }

    private void Work()
    {
        if (waiting)
        {
            if (Time.time >= waitUntil) GoToNextWorkPoint();
        }
        else if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f)
        {
            waiting = true;
            waitUntil = Time.time + Random.Range(waitMin, waitMax);
            Debug.Log($"[Operator] {name}: arrived at work point {currentIndex + 1}/{workPoints.Length}, waiting");
        }
    }

    private void GoToNextWorkPoint()
    {
        int next;
        if (randomOrder && workPoints.Length > 1)
        {
            next = currentIndex;
            while (next == currentIndex) next = Random.Range(0, workPoints.Length);
        }
        else
        {
            next = (currentIndex + 1) % workPoints.Length;
        }

        currentIndex = next;
        agent.isStopped = false;
        agent.SetDestination(destinations[currentIndex]);
        waiting = false;
        Debug.Log($"[Operator] {name}: going to work point {currentIndex + 1}/{workPoints.Length}");
    }

    private void EnterAlarmed()
    {
        state = OperatorState.Alarmed;
        currentStateName = "Alarmed";
        agent.isStopped = true;
        agent.ResetPath();
        nextReportTime = Time.time;
        Debug.Log($"[Operator] {name}: SPOTTED THE THIEF at {vision.LastSeenPosition}, calling the guards");
    }

    private void BackToWork()
    {
        state = OperatorState.Working;
        currentStateName = "Working";
        agent.isStopped = false;
        waiting = true;
        waitUntil = Time.time + 1f;
        Debug.Log($"[Operator] {name}: lost sight of the thief, back to work");
    }

    private void FaceTarget(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        Quaternion look = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
    }
}