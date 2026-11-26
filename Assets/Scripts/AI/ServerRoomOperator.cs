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
    [SerializeField] private float walkSpeed = 1.2f;
    [SerializeField] private float waitMin = 3f;
    [SerializeField] private float waitMax = 6f;
    [SerializeField] private float turnSpeed = 180f;

    [Header("Alarm")]
    [SerializeField] private float reportInterval = 5f;  // re-report the thief position while still seeing him
    [SerializeField] private float calmDownTime = 4f;    // seconds without seeing him before going back to work

    public string currentStateName = "Working"; // debug only
    private enum OperatorState { Working, Alarmed }

    private NavMeshAgent agent;
    private VisionSensor vision;
    private Transform[] workPoints;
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
    }

    private void Start()
    {
        if (workPointsParent == null || workPointsParent.childCount == 0)
        {
            Debug.LogError($"[Operator] {name}: no work points assigned!");
            enabled = false;
            return;
        }

        workPoints = new Transform[workPointsParent.childCount];
        for (int i = 0; i < workPoints.Length; i++)
            workPoints[i] = workPointsParent.GetChild(i);

        Debug.Log($"[Operator] {name}: start working ({workPoints.Length} work points)");
        waitUntil = Time.time; // go to the first point immediately
    }

    private void Update()
    {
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
        }
    }

    private void GoToNextWorkPoint()
    {
        int next = currentIndex;
        if (workPoints.Length > 1)
        {
            while (next == currentIndex) next = Random.Range(0, workPoints.Length);
        }
        else next = 0;

        currentIndex = next;
        agent.isStopped = false;
        agent.SetDestination(workPoints[currentIndex].position);
        waiting = false;
        Debug.Log($"[Operator] {name}: going to work point {currentIndex + 1}/{workPoints.Length}");
    }

    private void EnterAlarmed()
    {
        state = OperatorState.Alarmed;
        currentStateName = "Alarmed";
        agent.isStopped = true;
        agent.ResetPath();
        nextReportTime = Time.time; // report immediately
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