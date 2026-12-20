using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// ---------------------------------------------------------------
// PATROL: walk between waypoints, pause at each one.
// ---------------------------------------------------------------
public class PatrolState : IState
{
    private readonly GuardClassFSM guard;
    private bool waiting;
    private float waitTimer;

    public PatrolState(GuardClassFSM guard) { this.guard = guard; }
    public string Name => "Patrol";

    public void Enter()
    {
        guard.Agent.isStopped = false;
        guard.Agent.speed = guard.PatrolSpeed;
        waiting = true;                       // pause briefly, then go to the next point
        waitTimer = guard.WaitTimeAtPoint;
    }

    public void Tick()
    {
        if (waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                guard.GoToNextPatrolPoint();
            }
            return;
        }

        if (guard.HasArrived())
        {
            waiting = true;
            waitTimer = guard.WaitTimeAtPoint;
        }
    }

    public void Exit() { }
}

// ---------------------------------------------------------------
// SUSPICIOUS: stand still and turn toward the noise.
// ---------------------------------------------------------------
public class SuspiciousState : IState
{
    private readonly GuardClassFSM guard;
    private float timer;

    public SuspiciousState(GuardClassFSM guard) { this.guard = guard; }
    public string Name => "Suspicious";

    public void RestartTimer() { timer = 0f; }

    public void Enter()
    {
        guard.Agent.isStopped = true;
        timer = 0f;
    }

    public void Tick()
    {
        // Keep turning toward the most recent glimpse while the player remains visible.
        if (guard.Vision.DetectionProgress > 0.01f)
            guard.NoisePosition = guard.Vision.LastSeenPosition;

        Vector3 dir = guard.NoisePosition - guard.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(dir);
            guard.transform.rotation = Quaternion.RotateTowards(
                guard.transform.rotation, look, guard.TurnSpeed * Time.deltaTime);
        }

        timer += Time.deltaTime;
        if (timer >= guard.SuspiciousDuration)
        {
            guard.SearchCenter = guard.NoisePosition;
            guard.ChangeState(guard.Search, "nothing seen after turning toward the noise");
        }
    }

    public void Exit() { }
}

// ---------------------------------------------------------------
// CHASE: follow the last seen position of the player.
// ---------------------------------------------------------------
public class ChaseState : IState
{
    private readonly GuardClassFSM guard;
    private float repathTimer;
    private bool caughtRaised;

    public ChaseState(GuardClassFSM guard) { this.guard = guard; }
    public string Name => "Chase";

    public void Enter()
    {
        guard.Agent.isStopped = false;
        guard.Agent.speed = guard.ChaseSpeed;
        repathTimer = 0f;
        caughtRaised = false;
    }

    public void Tick()
    {
        if (!guard.Vision.IsSeeing && !caughtRaised)
        {
            guard.SearchCenter = guard.Vision.LastSeenPosition;
            guard.ChangeState(guard.Search,
                $"lost sight of the player (last seen {guard.Vision.LastSeenDistance:F1} m away)");
            return;
        }

        repathTimer -= Time.deltaTime;
        if (repathTimer <= 0f)
        {
            repathTimer = guard.RepathInterval;
            guard.Agent.SetDestination(guard.Vision.LastSeenPosition);
        }

        if (!caughtRaised && guard.IsWithinCatchRange(guard.Vision.LastSeenPosition))
        {
            caughtRaised = true;
            float verticalDistance = Mathf.Abs(guard.transform.position.y - guard.Vision.LastSeenPosition.y);
            Debug.Log($"[FSM-v2] {guard.name}: player caught! (horizontal={GuardClassFSM.FlatDistance(guard.transform.position, guard.Vision.LastSeenPosition):F2} m, vertical={verticalDistance:F2} m)");
            guard.RaisePlayerCaught();
        }
    }

    public void Exit() { }
}

// ---------------------------------------------------------------
// SEARCH: visit random reachable points around the last known position.
// From an alert, the first point is the reported position itself,
// and the 10 s countdown starts only once the guard has arrived there.
// ---------------------------------------------------------------
public class SearchState : IState
{
    private readonly GuardClassFSM guard;
    private readonly List<Vector3> points = new List<Vector3>();
    private int index;
    private bool waiting;
    private float waitTimer;
    private float timer;
    private bool travelling; // walking to the alert position, countdown not started yet

    public SearchState(GuardClassFSM guard) { this.guard = guard; }
    public string Name => "Search";

    public void Enter()
    {
        guard.Agent.isStopped = false;
        guard.Agent.speed = guard.SearchSpeed;
        timer = 0f;
        index = 0;
        waiting = false;

        bool fromAlert = guard.GoToCenterFirst;
        guard.GoToCenterFirst = false;

        GeneratePoints(fromAlert);
        travelling = fromAlert && points.Count > 0;
        if (points.Count > 0) guard.Agent.SetDestination(points[0]);
    }

    public void Tick()
    {
        if (travelling)
        {
            if (guard.HasArrived()) travelling = false;   // arrived: the countdown starts now
            else return;
        }

        timer += Time.deltaTime;
        if (timer >= guard.SearchTimeout)
        {
            guard.ChangeState(guard.Return, $"no contact for {guard.SearchTimeout:F0} s");
            return;
        }

        if (index >= points.Count) return; // all points checked, wait for the timeout

        if (waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                index++;
                if (index < points.Count) guard.Agent.SetDestination(points[index]);
            }
        }
        else if (guard.HasArrived())
        {
            waiting = true;
            waitTimer = guard.WaitTimeAtSearchPoint;
            Debug.Log($"[FSM-v2] {guard.name}: checked search point {index + 1}/{points.Count}");
        }
    }

    public void Exit() { }

    private void GeneratePoints(bool addLastKnownFirst)
    {
        points.Clear();
        NavMeshPath path = new NavMeshPath();

        if (addLastKnownFirst &&
            NavMesh.SamplePosition(guard.SearchCenter, out NavMeshHit first, 3f, NavMesh.AllAreas))
        {
            points.Add(first.position);
        }

        for (int i = 0; i < guard.SearchPointCount; i++)
        {
            for (int attempt = 0; attempt < 15; attempt++)
            {
                Vector2 r = Random.insideUnitCircle * guard.SearchRadius;
                Vector3 candidate = guard.SearchCenter + new Vector3(r.x, 0f, r.y);

                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(guard.transform.position, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete)
                {
                    points.Add(hit.position);
                    break;
                }
            }
        }

        string extra = addLastKnownFirst ? " (first = reported position)" : "";
        Debug.Log($"[FSM-v2] {guard.name}: search points generated: {points.Count}{extra} around {guard.SearchCenter}");
    }
}

// ---------------------------------------------------------------
// RETURN: walk back to the nearest patrol point, then resume patrol.
// ---------------------------------------------------------------
public class ReturnState : IState
{
    private readonly GuardClassFSM guard;
    private int returnIndex;

    public ReturnState(GuardClassFSM guard) { this.guard = guard; }
    public string Name => "Return";

    public void Enter()
    {
        guard.Agent.isStopped = false;
        guard.Agent.speed = guard.PatrolSpeed;
        returnIndex = guard.FindNearestPatrolPoint();
        guard.Agent.SetDestination(guard.PatrolPoints[returnIndex].position);
        Debug.Log($"[FSM-v2] {guard.name}: returning to patrol point {returnIndex}");
    }

    public void Tick()
    {
        if (guard.HasArrived())
        {
            guard.PatrolIndex = returnIndex;
            guard.ChangeState(guard.Patrol, "back on the patrol route");
        }
    }

    public void Exit() { }
}