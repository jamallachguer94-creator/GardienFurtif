using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class DebugFloorAtSelection
{
    [MenuItem("Gardien Furtif/Debug Floor At Selected Object")]
    public static void Run()
    {
        if (Selection.activeTransform == null)
        {
            Debug.LogWarning("[FloorDebug] select an object first (for example W1)");
            return;
        }

        Vector3 p = Selection.activeTransform.position;

        // Every collider crossed by a ray going straight down at this x,z (top to bottom)
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(p.x, 12f, p.z), Vector3.down, 20f, ~0,
                                               QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));

        Debug.Log($"[FloorDebug] at x={p.x:F1}, z={p.z:F1}: {hits.Length} collider(s) from top to bottom");
        foreach (RaycastHit h in hits)
            Debug.Log($"[FloorDebug]   y={h.point.y:F2}  {GetPath(h.collider.transform)}  trigger={h.collider.isTrigger}");

        if (NavMesh.SamplePosition(p, out NavMeshHit nh, 6f, NavMesh.AllAreas))
            Debug.Log($"[FloorDebug] nearest NavMesh within 6 m: y={nh.position.y:F2} (distance {nh.distance:F2})");
        else
            Debug.Log("[FloorDebug] NO NavMesh within 6 m");
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        int depth = 0;
        while (t.parent != null && depth < 3)
        {
            t = t.parent;
            path = t.name + "/" + path;
            depth++;
        }
        return path;
    }
}