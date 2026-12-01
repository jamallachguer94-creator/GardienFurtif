using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class GuardDoor : MonoBehaviour
{
    private class Hold
    {
        public float since;
        public float stoppedSince = -1f;
        public float lastSeen;
    }

    [Tooltip("DoorMech of each leaf: 1 for a normal door, 2 for a double door.")]
    [SerializeField] private DoorMech[] leaves;

    private const bool debugLog = true;
    private const float stopDistance = 0.4f;
    private const float chaseOpenDistance = 2.2f;
    private const float scanRadius = 3f;
    private const float scanInterval = 0.05f;
    private const float closeDistance = 2.3f;
    private const float closeDelay = 0.8f;
    private const float openAngle = 100f;
    private const float swingSpeed = 5f;
    private const float maxHeightDifference = 1.8f;
    private const float openTolerance = 20f;
    private const float stopPause = 0.3f;
    private const float forceOpenAfter = 1.5f;
    private const float holdTimeout = 4f;
    // The door line is extended by this much on each side (frame width).
    private const float doorMargin = 0.2f;

    private Vector3[] closedEuler;
    private Vector3[] freeDir;
    private Vector3 center;
    private Vector3 doorA;
    private Vector3 doorB;
    private NavMeshAgent[] agents;
    private readonly Dictionary<NavMeshAgent, GuardClassFSM> fsmOf = new Dictionary<NavMeshAgent, GuardClassFSM>();
    private readonly Dictionary<NavMeshAgent, Hold> held = new Dictionary<NavMeshAgent, Hold>();
    private readonly List<NavMeshAgent> toRelease = new List<NavMeshAgent>();
    private bool isOpen;
    private float lastNearTime;
    private float nextScan;

    private void Awake()
    {
        if (leaves == null || leaves.Length == 0) { enabled = false; return; }

        int n = leaves.Length;
        closedEuler = new Vector3[n];
        freeDir = new Vector3[n];

        for (int i = 0; i < n; i++)
        {
            DoorMech leaf = leaves[i];
            Transform t = leaf.transform;
            closedEuler[i] = t.eulerAngles;
            leaf.CloseRotation = closedEuler[i];
            leaf.OpenRotation = closedEuler[i];
            leaf.rotSpeed = swingSpeed;

            Bounds b;
            bool has = GetBounds(t, out b);
            Vector3 c = has ? b.center : t.position;
            Vector3 d = c - t.position;
            d.y = 0f;
            freeDir[i] = d.sqrMagnitude > 0.0001f
                ? d.normalized
                : Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
        }

        ComputeSpan(leaves, transform.position, out center, out doorA, out doorB);
    }

    private void Start()
    {
        agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
        foreach (NavMeshAgent a in agents)
            fsmOf[a] = a.GetComponentInParent<GuardClassFSM>();
    }

    private void OnDisable()
    {
        foreach (var kv in held)
            if (kv.Key != null && StateOf(kv.Key) != "Suspicious") kv.Key.isStopped = false;
        held.Clear();
    }

    // Select a door in the Scene view: the red line is the line a guard's path must cross.
    private void OnDrawGizmosSelected()
    {
        if (leaves == null || leaves.Length == 0) return;
        Vector3 c, a, b;
        ComputeSpan(leaves, transform.position, out c, out a, out b);
        Gizmos.color = Color.red;
        Gizmos.DrawLine(a, b);
        Gizmos.DrawWireSphere(c, 0.1f);
    }

    private void Update()
    {
        if (agents == null || Time.time < nextScan) return;
        nextScan = Time.time + scanInterval;

        bool wantOpen = false;
        bool someoneNear = false;
        Vector3 from = center;
        string openedBy = "";
        float best = float.MaxValue;

        for (int i = 0; i < agents.Length; i++)
        {
            NavMeshAgent a = agents[i];
            if (a == null || !a.isActiveAndEnabled || !a.isOnNavMesh) continue;

            Vector3 pos = a.transform.position;
            if (Mathf.Abs(pos.y - center.y) > maxHeightDifference) continue;

            float flat = Flat(pos - center).magnitude;
            if (flat < closeDistance) someoneNear = true;
            if (flat > scanRadius) continue;

            float pathDist = DistanceAlongPath(a);
            if (pathDist == float.MaxValue) continue;   // his path does not cross this door

            string state = StateOf(a);
            if (state == "Suspicious") continue;
            bool chasing = state == "Chase";
            if (pathDist > (chasing ? chaseOpenDistance : stopDistance)) continue;

            bool isGuard = fsmOf.TryGetValue(a, out GuardClassFSM f) && f != null;
            bool ready;

            if (chasing || !isGuard || LeavesOpen())
            {
                ready = true;
            }
            else
            {
                if (!held.TryGetValue(a, out Hold h))
                {
                    h = new Hold { since = Time.time };
                    held[a] = h;
                    a.isStopped = true;
                    a.velocity = Vector3.zero;
                    if (debugLog) Debug.Log($"[GuardDoor] {name}: {a.name} stopped, {pathDist:F2} m from the door");
                }
                h.lastSeen = Time.time;

                if (a.velocity.sqrMagnitude < 0.04f)
                {
                    if (h.stoppedSince < 0f) h.stoppedSince = Time.time;
                }
                else h.stoppedSince = -1f;

                ready = (h.stoppedSince >= 0f && Time.time - h.stoppedSince >= stopPause)
                        || Time.time - h.since >= forceOpenAfter;
            }

            if (!ready) continue;

            wantOpen = true;
            if (pathDist < best) { best = pathDist; from = pos; openedBy = a.name; }
        }

        if (wantOpen)
        {
            lastNearTime = Time.time;
            if (!isOpen)
            {
                if (debugLog) Debug.Log($"[GuardDoor] {name}: opening for {openedBy}");
                Open(from);
            }
        }
        else if (someoneNear)
        {
            lastNearTime = Time.time;
        }

        if (isOpen && !wantOpen && !someoneNear && Time.time - lastNearTime > closeDelay)
            Close();

        ReleaseHeld();
    }

    private void ReleaseHeld()
    {
        if (held.Count == 0) return;

        toRelease.Clear();
        bool open = LeavesOpen();

        foreach (var kv in held)
        {
            NavMeshAgent a = kv.Key;
            Hold h = kv.Value;
            if (a == null || !a.isActiveAndEnabled) { toRelease.Add(a); continue; }

            string s = StateOf(a);
            if (open || s == "Chase" || s == "Suspicious"
                || Time.time - h.since > holdTimeout
                || Time.time - h.lastSeen > 0.3f)
            {
                toRelease.Add(a);
            }
            else
            {
                a.isStopped = true;
            }
        }

        foreach (NavMeshAgent a in toRelease)
        {
            held.Remove(a);
            if (a != null && StateOf(a) != "Suspicious") a.isStopped = false;
        }
    }

    private void Open(Vector3 from)
    {
        for (int i = 0; i < leaves.Length; i++)
        {
            Vector3 sweep = Vector3.Cross(Vector3.up, freeDir[i]);
            Vector3 toGuard = Flat(from - leaves[i].transform.position);
            float angle = Vector3.Dot(sweep, toGuard) < 0f ? openAngle : -openAngle;
            leaves[i].OpenRotation = new Vector3(closedEuler[i].x, closedEuler[i].y + angle, closedEuler[i].z);
            leaves[i].doorBool = true;
        }
        isOpen = true;
    }

    private void Close()
    {
        for (int i = 0; i < leaves.Length; i++) leaves[i].doorBool = false;
        isOpen = false;
    }

    private bool LeavesOpen()
    {
        if (!isOpen) return false;
        for (int i = 0; i < leaves.Length; i++)
        {
            float diff = Quaternion.Angle(leaves[i].transform.rotation, Quaternion.Euler(leaves[i].OpenRotation));
            if (diff > openTolerance) return false;
        }
        return true;
    }

    // Distance the guard still has to walk until his path CROSSES the door line.
    // float.MaxValue if it never crosses it (walking past or along the door).
    private float DistanceAlongPath(NavMeshAgent a)
    {
        if (a.pathPending || !a.hasPath) return float.MaxValue;

        Vector3[] c = a.path.corners;
        if (c == null || c.Length < 2) return float.MaxValue;

        Vector3 s = doorB - doorA;
        s.y = 0f;
        float sLen = s.magnitude;
        if (sLen < 0.01f) return float.MaxValue;
        float margin = doorMargin / sLen;

        float travelled = 0f;
        for (int i = 1; i < c.Length; i++)
        {
            Vector3 p0 = c[i - 1];
            Vector3 p1 = c[i];
            float segLen = Vector3.Distance(p0, p1);

            Vector3 r = p1 - p0;
            r.y = 0f;
            float rxs = Cross(r, s);
            if (Mathf.Abs(rxs) > 0.0001f)
            {
                Vector3 qp = doorA - p0;
                qp.y = 0f;
                float t = Cross(qp, s) / rxs;
                float u = Cross(qp, r) / rxs;
                if (t >= 0f && t <= 1f && u >= -margin && u <= 1f + margin)
                {
                    float y = Mathf.Lerp(p0.y, p1.y, t);
                    if (Mathf.Abs(y - center.y) <= maxHeightDifference)
                        return travelled + segLen * t;
                }
            }

            travelled += segLen;
            if (travelled > scanRadius + 2f) break;
        }
        return float.MaxValue;
    }

    private static float Cross(Vector3 a, Vector3 b) { return a.x * b.z - a.z * b.x; }

    // The closed door as a horizontal line (along its longest side), centred on the leaves.
    private static void ComputeSpan(DoorMech[] ls, Vector3 fallback, out Vector3 c, out Vector3 a, out Vector3 b)
    {
        Bounds all = new Bounds();
        bool has = false;
        foreach (DoorMech l in ls)
        {
            if (l == null) continue;
            Bounds lb;
            if (!GetBounds(l.transform, out lb)) continue;
            if (!has) { all = lb; has = true; }
            else all.Encapsulate(lb);
        }

        if (!has) { c = fallback; a = c + Vector3.left * 0.5f; b = c + Vector3.right * 0.5f; return; }

        c = all.center;
        Vector3 axis = all.extents.x >= all.extents.z ? Vector3.right : Vector3.forward;
        float half = Mathf.Max(all.extents.x, all.extents.z);
        a = c - axis * half;
        b = c + axis * half;
    }

    private string StateOf(NavMeshAgent a)
    {
        return fsmOf.TryGetValue(a, out GuardClassFSM f) && f != null ? f.CurrentStateName : "";
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static bool GetBounds(Transform root, out Bounds b)
    {
        b = new Bounds();
        Renderer[] rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return true;
    }
}