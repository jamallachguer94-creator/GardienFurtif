#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Assigns each guard to the closest patrol route on its floor and connects
/// caught events to MissionManager. This tool only modifies the currently
/// open scene; it never rebuilds Office_Heist or changes level geometry.
/// </summary>
public static class GuardAIIntegrationSetup
{
    [MenuItem("Tools/Gardien Furtif/Guard AI/Setup Patrol Routes + Mission Bridge")]
    private static void SetupCurrentScene()
    {
        GuardClassFSM[] guards =
            Object.FindObjectsByType<GuardClassFSM>(FindObjectsSortMode.None);

        if (guards.Length == 0)
        {
            Debug.LogWarning(
                "[GuardAIIntegrationSetup] No GuardClassFSM found. Open Office_Heist_Guards to configure Miloud's guard test scene.");
            return;
        }

        Transform[] allTransforms =
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);

        List<Transform> routes = new List<Transform>();
        foreach (Transform candidate in allTransforms)
        {
            if (candidate == null ||
                !candidate.name.StartsWith("Route_") ||
                candidate.childCount == 0)
                continue;

            routes.Add(candidate);
        }

        if (routes.Count == 0)
        {
            Debug.LogWarning(
                "[GuardAIIntegrationSetup] No Route_ objects with waypoint children were found in the open scene.");
            return;
        }

        int patrolsAssigned = 0;
        int bridgesAdded = 0;
        int animationDriversAdded = 0;

        foreach (GuardClassFSM guard in guards)
        {
            if (guard == null)
                continue;

            Transform route = FindBestRoute(guard.transform.position, routes);
            if (route != null)
            {
                SerializedObject serializedGuard = new SerializedObject(guard);
                SerializedProperty routeProperty =
                    serializedGuard.FindProperty("patrolRoute");

                if (routeProperty != null)
                {
                    Undo.RecordObject(guard, "Assign guard patrol route");
                    routeProperty.objectReferenceValue = route;
                    serializedGuard.ApplyModifiedProperties();
                    patrolsAssigned++;

                    Debug.Log(
                        "[GuardAIIntegrationSetup] " + guard.name +
                        " assigned to " + route.name + ".",
                        guard);
                }
            }

            if (guard.GetComponent<GuardMissionFailBridge>() == null)
            {
                Undo.AddComponent<GuardMissionFailBridge>(guard.gameObject);
                bridgesAdded++;
            }

            if (guard.GetComponentInChildren<Animator>() != null &&
                guard.GetComponent<GuardAnimationDriver>() == null)
            {
                Undo.AddComponent<GuardAnimationDriver>(guard.gameObject);
                animationDriversAdded++;
            }
        }

        EditorSceneManager.MarkAllScenesDirty();

        Debug.Log(
            "[GuardAIIntegrationSetup] Completed. Guards found: " + guards.Length +
            "; patrol routes assigned: " + patrolsAssigned +
            "; mission bridges added: " + bridgesAdded +
            "; animation drivers added: " + animationDriversAdded +
            ". Review the assigned routes, then save the scene.");
    }

    private static Transform FindBestRoute(
        Vector3 guardPosition,
        List<Transform> routes)
    {
        Transform bestRoute = null;
        float bestScore = float.PositiveInfinity;

        foreach (Transform route in routes)
        {
            Vector3 center;
            if (!TryGetRouteCenter(route, out center))
                continue;

            float verticalDistance = Mathf.Abs(guardPosition.y - center.y);
            Vector2 guardXZ = new Vector2(guardPosition.x, guardPosition.z);
            Vector2 routeXZ = new Vector2(center.x, center.z);
            float horizontalDistance = Vector2.Distance(guardXZ, routeXZ);

            // Different floors are several metres apart. The strong vertical
            // penalty prevents choosing a geometrically close route upstairs.
            float score = verticalDistance * 20f + horizontalDistance;

            if (score < bestScore)
            {
                bestScore = score;
                bestRoute = route;
            }
        }

        return bestRoute;
    }

    private static bool TryGetRouteCenter(Transform route, out Vector3 center)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;

        CollectWaypointPositions(route, ref sum, ref count);

        if (count == 0)
        {
            center = route.position;
            return route.childCount > 0;
        }

        center = sum / count;
        return true;
    }

    private static void CollectWaypointPositions(
        Transform parent,
        ref Vector3 sum,
        ref int count)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child == null)
                continue;

            sum += child.position;
            count++;
            CollectWaypointPositions(child, ref sum, ref count);
        }
    }
}
#endif
