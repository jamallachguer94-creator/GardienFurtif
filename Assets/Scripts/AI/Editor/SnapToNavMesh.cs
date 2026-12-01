using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Edit-mode helper: moves selected guards (or the waypoints inside a selected route) onto the NavMesh.
public static class SnapToNavMesh
{
    [MenuItem("Tools/Guard AI/Snap Selected To NavMesh")]
    private static void Snap()
    {
        int moved = 0, failed = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                if (SnapOne(go.transform, agent.baseOffset)) moved++; else failed++;
            }
            else
            {
                foreach (Transform child in go.transform)
                    if (SnapOne(child, 0f)) moved++; else failed++;
            }
        }
        Debug.Log($"[SnapToNavMesh] moved {moved}, no NavMesh nearby for {failed}");
    }

    private static bool SnapOne(Transform t, float yOffset)
    {
        if (!NavMesh.SamplePosition(t.position, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return false;
        Undo.RecordObject(t, "Snap to NavMesh");
        t.position = hit.position + Vector3.up * yOffset;
        return true;
    }
}