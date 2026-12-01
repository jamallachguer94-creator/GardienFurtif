using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Checks that a guard can really walk from each waypoint of a route to the next one.
public static class RouteCheck
{
    [MenuItem("Tools/Guard AI/Check Selected Routes")]
    private static void Check()
    {
        foreach (GameObject go in Selection.gameObjects)
        {
            Transform route = go.transform;
            int n = route.childCount;
            if (n < 2)
            {
                Debug.LogWarning($"[RouteCheck] {route.name}: needs at least 2 waypoints");
                continue;
            }

            int bad = 0;
            for (int i = 0; i < n; i++)
            {
                Transform a = route.GetChild(i);
                Transform b = route.GetChild((i + 1) % n);
                var path = new NavMeshPath();
                bool ok = NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)
                          && path.status == NavMeshPathStatus.PathComplete;
                if (!ok)
                {
                    bad++;
                    Debug.LogWarning($"[RouteCheck] {route.name}: no complete path from {a.name} to {b.name}", a);
                }
            }
            Debug.Log(bad == 0
                ? $"[RouteCheck] {route.name}: all {n} links OK"
                : $"[RouteCheck] {route.name}: {bad} link(s) cannot be walked");
        }
    }
}