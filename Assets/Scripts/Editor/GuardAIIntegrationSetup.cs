#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Repairs the patrol references in Miloud's dedicated guard test scene and
/// adds the mission-failure bridge to all guards found in the open scene.
/// It does not rebuild or modify the Office_Heist environment.
/// </summary>
public static class GuardAIIntegrationSetup
{
    private static readonly Dictionary<string, string> GuardRoutes =
        new Dictionary<string, string>
        {
            { "Guard_1", "Route_F1_Left" },
            { "Guard_2", "Route_F1_Right" },
            { "Guard_3", "Route_F2" },
            { "Guard_4", "Route_F3" }
        };

    [MenuItem("Tools/Gardien Furtif/Guard AI/Setup Patrol Routes + Mission Bridge")]
    private static void SetupCurrentScene()
    {
        GuardClassFSM[] guards =
            Object.FindObjectsByType<GuardClassFSM>(FindObjectsSortMode.None);

        if (guards.Length == 0)
        {
            Debug.LogWarning(
                "[GuardAIIntegrationSetup] No GuardClassFSM objects were found in the open scene. Open Office_Heist_Guards to configure Miloud's test guards.");
            return;
        }

        int patrolsAssigned = 0;
        int bridgesAdded = 0;
        int animationDriversAdded = 0;
        int routesMissing = 0;

        foreach (GuardClassFSM guard in guards)
        {
            if (guard == null)
                continue;

            if (GuardRoutes.TryGetValue(guard.gameObject.name, out string routeName))
            {
                GameObject routeObject = GameObject.Find(routeName);
                if (routeObject != null)
                {
                    SerializedObject serializedGuard = new SerializedObject(guard);
                    SerializedProperty routeProperty =
                        serializedGuard.FindProperty("patrolRoute");

                    if (routeProperty != null)
                    {
                        Undo.RecordObject(guard, "Assign guard patrol route");
                        routeProperty.objectReferenceValue = routeObject.transform;
                        serializedGuard.ApplyModifiedProperties();
                        patrolsAssigned++;
                    }
                }
                else
                {
                    routesMissing++;
                    Debug.LogWarning(
                        "[GuardAIIntegrationSetup] Route not found: " + routeName +
                        " (expected for " + guard.name + ").",
                        guard);
                }
            }
            else
            {
                Debug.LogWarning(
                    "[GuardAIIntegrationSetup] No automatic route mapping exists for " +
                    guard.name + ". Assign its Patrol Route manually in the Inspector.",
                    guard);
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
            "[GuardAIIntegrationSetup] Completed. Patrol routes assigned: " +
            patrolsAssigned + "; mission bridges added: " + bridgesAdded +
            "; animation drivers added: " + animationDriversAdded +
            "; missing routes: " + routesMissing +
            ". Save the scene after reviewing the Hierarchy.");
    }
}
#endif
