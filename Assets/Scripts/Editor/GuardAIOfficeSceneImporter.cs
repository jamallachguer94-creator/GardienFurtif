#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Imports Miloud's complete guard instances (including their child character rigs)
/// and patrol routes into Jamal's dedicated Office_Heist_AI_Test scene.
/// The original Office_Heist scene is deliberately not accepted as a target.
/// A fresh NavMesh is baked against the target scene geometry.
/// </summary>
public static class GuardAIOfficeSceneImporter
{
    private const string TargetSceneName = "Office_Heist_AI_Test";
    private const string SourceScenePath = "Assets/Office_Heist_Guards.unity";
    private const string ImportRootName = "GuardAI_OfficeIntegration";
    private const float NavMeshSampleDistance = 2.0f;

    private static readonly string[] GuardNames =
    {
        "Guard_1", "Guard_2", "Guard_3", "Guard_4"
    };

    private static readonly string[] RouteNames =
    {
        "Route_F1_Left", "Route_F1_Right", "Route_F2", "Route_F3"
    };

    private static readonly Dictionary<string, string> GuardRouteMap =
        new Dictionary<string, string>
        {
            { "Guard_1", "Route_F1_Left" },
            { "Guard_2", "Route_F3" },
            { "Guard_3", "Route_F1_Right" },
            { "Guard_4", "Route_F2" }
        };

    [MenuItem("Tools/Gardien Furtif/Guard AI/Import Guards Into Office AI Test", false, 5)]
    public static void ImportIntoOfficeTestScene()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Guard AI Import",
                "Stop Play Mode before importing the guards.",
                "OK");
            return;
        }

        Scene targetScene = SceneManager.GetActiveScene();
        if (!targetScene.IsValid() ||
            !targetScene.isLoaded ||
            targetScene.name != TargetSceneName)
        {
            EditorUtility.DisplayDialog(
                "Guard AI Import — Safe Scene Required",
                "Open the duplicate scene named '" + TargetSceneName + "' first.\n\n" +
                "The original 'Office_Heist' scene is intentionally blocked by this tool.",
                "OK");
            return;
        }

        bool hasOfficeEnvironment = targetScene.GetRootGameObjects().Any(go =>
            go.name == "FOB_LOD" ||
            go.name == "OfficeEnvironment_Generated" ||
            go.name == "OfficeHeist_Generated");

        if (!hasOfficeEnvironment)
        {
            EditorUtility.DisplayDialog(
                "Guard AI Import",
                "The active test scene does not contain a recognised office environment root. " +
                "No objects were imported.",
                "OK");
            return;
        }

        bool alreadyImported = targetScene.GetRootGameObjects().Any(go =>
            go.name == ImportRootName ||
            GuardNames.Contains(go.name));

        if (alreadyImported)
        {
            EditorUtility.DisplayDialog(
                "Guard AI Import",
                "Guard AI objects already appear to exist in this test scene. " +
                "The tool will not create duplicates.",
                "OK");
            return;
        }

        Scene sourceScene = SceneManager.GetSceneByPath(SourceScenePath);
        bool openedSourceHere = !sourceScene.IsValid() || !sourceScene.isLoaded;
        GameObject importRoot = null;
        List<GuardDoor> addedDoorControllers = new List<GuardDoor>();
        bool importCompleted = false;

        try
        {
            if (openedSourceHere)
                sourceScene = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);

            if (!sourceScene.IsValid() || !sourceScene.isLoaded)
                throw new System.InvalidOperationException(
                    "Could not load the source scene: " + SourceScenePath);

            Dictionary<string, GameObject> sourceRoots =
                sourceScene.GetRootGameObjects().ToDictionary(go => go.name, go => go);

            foreach (string name in GuardNames)
            {
                if (!sourceRoots.ContainsKey(name))
                    throw new System.InvalidOperationException(
                        "Source scene is missing " + name + ".");
                if (sourceRoots[name].GetComponent<GuardClassFSM>() == null)
                    throw new System.InvalidOperationException(
                        name + " does not contain GuardClassFSM.");
            }

            foreach (string name in RouteNames)
            {
                if (!sourceRoots.ContainsKey(name) ||
                    sourceRoots[name].transform.childCount == 0)
                    throw new System.InvalidOperationException(
                        "Source scene is missing patrol route " + name + " or its waypoints.");
            }

            SceneManager.SetActiveScene(targetScene);

            importRoot = new GameObject(ImportRootName);
            SceneManager.MoveGameObjectToScene(importRoot, targetScene);
            Undo.RegisterCreatedObjectUndo(importRoot, "Create Guard AI Office Integration");

            Dictionary<string, Transform> importedRoutes =
                new Dictionary<string, Transform>();
            Dictionary<string, GameObject> importedGuards =
                new Dictionary<string, GameObject>();

            // Copy complete route hierarchies, preserving all waypoint transforms.
            foreach (string routeName in RouteNames)
            {
                GameObject clone = CloneRootIntoTarget(
                    sourceRoots[routeName], targetScene, importRoot.transform);
                importedRoutes.Add(routeName, clone.transform);
            }

            // Clone complete guard roots, including scene-added character models and Animator children.
            foreach (string guardName in GuardNames)
            {
                GameObject clone = CloneRootIntoTarget(
                    sourceRoots[guardName], targetScene, importRoot.transform);
                importedGuards.Add(guardName, clone);
            }

            if (openedSourceHere)
                EditorSceneManager.CloseScene(sourceScene, true);

            SceneManager.SetActiveScene(targetScene);

            // Build a new NavMesh for the target office; do not reuse the test scene's baked data.
            GameObject navMeshObject = new GameObject("AI_NavMesh_OfficeTest");
            SceneManager.MoveGameObjectToScene(navMeshObject, targetScene);
            navMeshObject.transform.SetParent(importRoot.transform, false);
            Undo.RegisterCreatedObjectUndo(navMeshObject, "Create Office Test NavMesh");

            NavMeshSurface surface = Undo.AddComponent<NavMeshSurface>(navMeshObject);
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.layerMask = ~0;
            surface.BuildNavMesh();

            int snappedWaypoints = 0;
            int unsnappedWaypoints = 0;

            foreach (Transform route in importedRoutes.Values)
            {
                foreach (Transform waypoint in route.GetComponentsInChildren<Transform>(true))
                {
                    if (waypoint == route)
                        continue;

                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(
                        waypoint.position,
                        out hit,
                        NavMeshSampleDistance,
                        NavMesh.AllAreas))
                    {
                        Undo.RecordObject(waypoint, "Align guard patrol waypoint to office NavMesh");
                        waypoint.position = hit.position;
                        snappedWaypoints++;
                    }
                    else
                    {
                        unsnappedWaypoints++;
                        Debug.LogWarning(
                            "[GuardAIOfficeSceneImporter] Could not find NavMesh near waypoint " +
                            waypoint.name + ". Review this point in the Scene view.",
                            waypoint);
                    }
                }
            }

            int guardsAligned = 0;
            foreach (KeyValuePair<string, GameObject> pair in importedGuards)
            {
                GameObject guardObject = pair.Value;
                GuardClassFSM fsm = guardObject.GetComponent<GuardClassFSM>();
                NavMeshAgent agent = guardObject.GetComponent<NavMeshAgent>();

                Transform route;
                if (!importedRoutes.TryGetValue(GuardRouteMap[pair.Key], out route))
                    continue;

                SerializedObject serializedGuard = new SerializedObject(fsm);
                SerializedProperty routeProperty = serializedGuard.FindProperty("patrolRoute");
                if (routeProperty != null)
                {
                    routeProperty.objectReferenceValue = route;
                    serializedGuard.ApplyModifiedProperties();
                }

                if (guardObject.GetComponent<GuardMissionFailBridge>() == null)
                    Undo.AddComponent<GuardMissionFailBridge>(guardObject);

                if (agent != null)
                {
                    Vector3 estimatedFloorPosition =
                        guardObject.transform.position - Vector3.up * agent.baseOffset;
                    NavMeshHit guardHit;

                    if (NavMesh.SamplePosition(
                        estimatedFloorPosition,
                        out guardHit,
                        NavMeshSampleDistance,
                        NavMesh.AllAreas))
                    {
                        Undo.RecordObject(
                            guardObject.transform,
                            "Align guard to office NavMesh");
                        guardObject.transform.position =
                            guardHit.position + Vector3.up * agent.baseOffset;
                        guardsAligned++;
                    }
                    else
                    {
                        Debug.LogWarning(
                            "[GuardAIOfficeSceneImporter] Could not find NavMesh near " +
                            pair.Key + ". The guard position was left unchanged.",
                            guardObject);
                    }
                }

                if (guardObject.GetComponent<GuardAnimationDriver>() == null &&
                    guardObject.GetComponentInChildren<Animator>(true) != null)
                {
                    Undo.AddComponent<GuardAnimationDriver>(guardObject);
                }
            }

            // Add the project door adapter beside every existing compatible door controller.
            int doorControllersAdded = 0;
            MonoBehaviour[] behaviours =
                UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);

            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour == null ||
                    behaviour.gameObject.scene != targetScene ||
                    !(behaviour is IGuardOperableDoor))
                    continue;

                if (behaviour.GetComponent<GuardDoor>() == null)
                {
                    GuardDoor added = Undo.AddComponent<GuardDoor>(behaviour.gameObject);
                    addedDoorControllers.Add(added);
                    doorControllersAdded++;
                }
            }

            EditorSceneManager.MarkSceneDirty(targetScene);
            Selection.activeGameObject = importRoot;
            importCompleted = true;

            Debug.Log(
                "[GuardAIOfficeSceneImporter] Imported 4 guards and 4 patrol routes into " +
                TargetSceneName + ". NavMesh rebuilt for this office. " +
                "Waypoints aligned: " + snappedWaypoints +
                "; waypoints needing review: " + unsnappedWaypoints +
                "; guards aligned: " + guardsAligned +
                "; door controllers added: " + doorControllersAdded +
                ". Review the Scene view, then save with Ctrl+S.");

            EditorUtility.DisplayDialog(
                "Guard AI Imported",
                "The four guards, their patrol routes and character models were copied into " +
                TargetSceneName + ". A fresh NavMesh was built for this scene.\n\n" +
                "Review the guards in Scene view, then press Ctrl+S. " +
                "Do not merge this test scene into the original scene yet.",
                "OK");
        }
        catch (System.Exception exception)
        {
            if (!importCompleted)
            {
                // Roll back partial work so a failed attempt never leaves half-imported guards.
                foreach (GuardDoor doorController in addedDoorControllers)
                {
                    if (doorController != null)
                        Undo.DestroyObjectImmediate(doorController);
                }

                if (importRoot != null)
                    Undo.DestroyObjectImmediate(importRoot);

                if (targetScene.IsValid() && targetScene.isLoaded)
                    EditorSceneManager.MarkSceneDirty(targetScene);
            }

            Debug.LogError("[GuardAIOfficeSceneImporter] Import failed: " + exception);
            EditorUtility.DisplayDialog(
                "Guard AI Import Failed",
                exception.Message + "\n\nNo changes were made to the original Office_Heist scene.",
                "OK");
        }
        finally
        {
            if (openedSourceHere &&
                sourceScene.IsValid() &&
                sourceScene.isLoaded)
            {
                EditorSceneManager.CloseScene(sourceScene, true);
            }

            if (targetScene.IsValid() && targetScene.isLoaded)
                SceneManager.SetActiveScene(targetScene);
        }
    }

    private static GameObject CloneRootIntoTarget(
        GameObject source,
        Scene targetScene,
        Transform parent)
    {
        GameObject clone = UnityEngine.Object.Instantiate(source);
        clone.name = source.name;

        if (clone.transform.parent != null)
            clone.transform.SetParent(null, true);

        if (clone.scene != targetScene)
            SceneManager.MoveGameObjectToScene(clone, targetScene);

        clone.transform.SetParent(parent, true);
        Undo.RegisterCreatedObjectUndo(clone, "Import " + source.name);
        return clone;
    }
}
#endif
