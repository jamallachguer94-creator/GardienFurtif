#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only pre-demo audit for the primary Gardien Furtif gameplay scene.
/// Opens the scene additively when needed and never saves or edits scene objects.
/// </summary>
public static class GardienFurtifProjectAudit
{
    private const string GameplayScenePath = "Assets/Scenes/Office_Heist_AI_Test.unity";

    [MenuItem("Tools/Gardien Furtif/Run Project Audit")]
    public static void RunProjectAudit()
    {
        StringBuilder report = new StringBuilder();
        int errors = 0;
        int warnings = 0;

        report.AppendLine("GARDIEN FURTIF — PROJECT AUDIT");
        report.AppendLine("Scene: " + GameplayScenePath);
        report.AppendLine("This audit is read-only. It does not save scene changes.");
        report.AppendLine();

        Scene previousActiveScene = SceneManager.GetActiveScene();
        Scene gameplayScene = SceneManager.GetSceneByPath(GameplayScenePath);
        bool openedSceneHere = false;

        try
        {
            SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameplayScenePath);
            if (sceneAsset == null)
            {
                AddError(report, ref errors, "The primary gameplay scene asset could not be found.");
            }

            bool sceneEnabledInBuild = false;
            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                if (buildScenes[i].path == GameplayScenePath && buildScenes[i].enabled)
                {
                    sceneEnabledInBuild = true;
                    break;
                }
            }

            if (sceneEnabledInBuild)
                AddPass(report, "Primary gameplay scene is enabled in Build Settings.");
            else
                AddError(report, ref errors, "Primary gameplay scene is missing or disabled in Build Settings.");

            if (!gameplayScene.IsValid() || !gameplayScene.isLoaded)
            {
                gameplayScene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);
                openedSceneHere = true;
            }

            if (!gameplayScene.IsValid() || !gameplayScene.isLoaded)
                throw new InvalidOperationException("Unity could not load the primary gameplay scene.");

            GameObject[] roots = gameplayScene.GetRootGameObjects();
            List<GameObject> allObjects = new List<GameObject>(256);
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null)
                    CollectHierarchy(roots[i].transform, allObjects);
            }

            int missingScripts = CountMissingScripts(allObjects);
            if (missingScripts == 0)
                AddPass(report, "No missing MonoBehaviour script references were found.");
            else
                AddError(report, ref errors, "Found " + missingScripts + " missing script component(s).");

            int players = CountComponents<PlayerMovement>(roots);
            int missions = CountComponents<MissionManager>(roots);
            int lootManagers = CountComponents<LootManager>(roots);
            int exits = CountComponents<MissionExitZone>(roots);
            int collectibles = CountComponents<LootCollectible>(roots);

            AddCount(report, "PlayerMovement", players);
            AddCount(report, "MissionManager", missions);
            AddCount(report, "LootManager", lootManagers);
            AddCount(report, "MissionExitZone", exits);
            AddCount(report, "LootCollectible", collectibles);

            if (players == 0)
                AddError(report, ref errors, "No PlayerMovement was found in the gameplay scene.");
            else if (players > 1)
                AddWarning(report, ref warnings, "Multiple PlayerMovement components were found. Confirm only one is active during gameplay.");
            else
                AddPass(report, "A single PlayerMovement component was found.");

            if (missions == 0)
                AddError(report, ref errors, "No MissionManager was found in the gameplay scene.");
            else if (missions > 1)
                AddWarning(report, ref warnings, "Multiple MissionManager components were found; the duplicate guard will disable extras at runtime.");
            else
                AddPass(report, "A single MissionManager was found.");

            if (lootManagers > 1)
                AddWarning(report, ref warnings, "Multiple LootManager components were found; verify the active instance in Play Mode.");

            int classFsmCount = CountComponents<GuardClassFSM>(roots);
            int enumFsmCount = CountComponents<GuardEnumFSM>(roots);
            int simpleGuardCount = CountComponents<Guard>(roots);
            int visionCount = CountComponents<VisionSensor>(roots);
            int hearingCount = CountComponents<HearingSensor>(roots);
            int bridgeCount = CountComponents<GuardMissionFailBridge>(roots);

            report.AppendLine();
            report.AppendLine("GUARD AI COMPONENTS");
            AddCount(report, "GuardClassFSM", classFsmCount);
            AddCount(report, "GuardEnumFSM", enumFsmCount);
            AddCount(report, "Legacy Guard patrol controller", simpleGuardCount);
            AddCount(report, "VisionSensor", visionCount);
            AddCount(report, "HearingSensor", hearingCount);
            AddCount(report, "GuardMissionFailBridge", bridgeCount);

            if (classFsmCount + enumFsmCount + simpleGuardCount == 0)
                AddWarning(report, ref warnings, "No guard controller was found. Confirm that the intended guard prefabs are present.");
            if (classFsmCount > 0 && enumFsmCount > 0)
                AddWarning(report, ref warnings, "Both FSM implementations are present. Confirm that they are not attached to the same guard or running as duplicate controllers.");
            if (visionCount < classFsmCount + enumFsmCount)
                AddWarning(report, ref warnings, "There are fewer VisionSensor components than FSM guard controllers.");
            if (bridgeCount < classFsmCount)
                AddWarning(report, ref warnings, "Some class-FSM guards may be missing GuardMissionFailBridge components.");

            for (int i = 0; i < allObjects.Count; i++)
            {
                GameObject currentObject = allObjects[i];
                GuardClassFSM classFsm = currentObject.GetComponent<GuardClassFSM>();
                GuardEnumFSM enumFsm = currentObject.GetComponent<GuardEnumFSM>();
                Guard simpleGuard = currentObject.GetComponent<Guard>();

                int controllersOnObject = (classFsm != null ? 1 : 0) +
                                          (enumFsm != null ? 1 : 0) +
                                          (simpleGuard != null ? 1 : 0);

                if (controllersOnObject > 1)
                    AddWarning(report, ref warnings, currentObject.name + " has multiple guard movement/state controllers. They may compete for the same NavMeshAgent.");

                if (classFsm != null)
                {
                    NavMeshAgent agent = currentObject.GetComponent<NavMeshAgent>();
                    if (agent == null)
                        AddError(report, ref errors, currentObject.name + " has GuardClassFSM but no NavMeshAgent.");
                    else if (!agent.enabled)
                        AddWarning(report, ref warnings, currentObject.name + " has a disabled NavMeshAgent.");

                    SerializedObject serialized = new SerializedObject(classFsm);
                    SerializedProperty route = serialized.FindProperty("patrolRoute");
                    SerializedProperty points = serialized.FindProperty("patrolPoints");
                    bool hasRoute = route != null && route.objectReferenceValue != null;
                    bool hasPoints = points != null && points.isArray && points.arraySize > 0;
                    if (!hasRoute && !hasPoints)
                        AddWarning(report, ref warnings, currentObject.name + " has no patrol route or patrol points assigned.");
                    else if (hasRoute)
                    {
                        Transform routeTransform = route.objectReferenceValue as Transform;
                        if (routeTransform == null || routeTransform.childCount == 0)
                            AddWarning(report, ref warnings, currentObject.name + " has a patrol route with no waypoint children.");
                    }
                }

                if (enumFsm != null)
                {
                    SerializedObject serialized = new SerializedObject(enumFsm);
                    SerializedProperty points = serialized.FindProperty("patrolPoints");
                    if (points == null || !points.isArray || points.arraySize == 0)
                        AddWarning(report, ref warnings, currentObject.name + " (enum FSM) has no patrol points assigned.");
                }

                if (simpleGuard != null)
                {
                    SerializedObject serialized = new SerializedObject(simpleGuard);
                    SerializedProperty points = serialized.FindProperty("patrolPoints");
                    if (points == null || !points.isArray || points.arraySize == 0)
                        AddWarning(report, ref warnings, currentObject.name + " (legacy Guard) has no patrol points assigned.");
                }
            }

            if (classFsmCount + enumFsmCount > 0)
            {
                NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
                if (triangulation.vertices == null || triangulation.vertices.Length == 0)
                    AddWarning(report, ref warnings, "No baked NavMesh triangulation is available in the Editor right now. Confirm the NavMesh setup and test agent placement in Play Mode.");
                else
                    AddPass(report, "NavMesh triangulation is present (" + triangulation.vertices.Length + " vertices).");
            }

            if (collectibles == 0)
                AddWarning(report, ref warnings, "No LootCollectible objects were found. Confirm whether the mission uses another collectible type.");

            report.AppendLine();
            report.AppendLine("SUMMARY");
            report.AppendLine("Errors: " + errors);
            report.AppendLine("Warnings: " + warnings);
            report.AppendLine("Runtime behaviour and standalone builds must still be tested separately.");
        }
        catch (Exception exception)
        {
            AddError(report, ref errors, "Audit could not complete: " + exception.GetType().Name + " — " + exception.Message);
        }
        finally
        {
            if (openedSceneHere && gameplayScene.IsValid() && gameplayScene.isLoaded)
                EditorSceneManager.CloseScene(gameplayScene, true);

            if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                SceneManager.SetActiveScene(previousActiveScene);
        }

        string finalReport = report.ToString();
        if (errors > 0)
            Debug.LogError(finalReport);
        else if (warnings > 0)
            Debug.LogWarning(finalReport);
        else
            Debug.Log(finalReport);

        EditorUtility.DisplayDialog(
            "Gardien Furtif — Project Audit",
            "Errors: " + errors + "\\nWarnings: " + warnings + "\\n\\nThe full audit report is available in the Unity Console.",
            "OK");
    }

    private static void CollectHierarchy(Transform current, List<GameObject> results)
    {
        results.Add(current.gameObject);
        for (int i = 0; i < current.childCount; i++)
            CollectHierarchy(current.GetChild(i), results);
    }

    private static int CountMissingScripts(List<GameObject> objects)
    {
        int count = 0;
        for (int i = 0; i < objects.Count; i++)
        {
            Component[] components = objects[i].GetComponents<Component>();
            for (int j = 0; j < components.Length; j++)
            {
                if (components[j] == null)
                    count++;
            }
        }
        return count;
    }

    private static int CountComponents<T>(GameObject[] roots) where T : Component
    {
        int count = 0;
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null)
                continue;

            T[] components = roots[i].GetComponentsInChildren<T>(true);
            count += components.Length;
        }
        return count;
    }

    private static void AddPass(StringBuilder report, string message)
    {
        report.AppendLine("[PASS] " + message);
    }

    private static void AddCount(StringBuilder report, string label, int count)
    {
        report.AppendLine("  " + label + ": " + count);
    }

    private static void AddWarning(StringBuilder report, ref int warnings, string message)
    {
        warnings++;
        report.AppendLine("[WARN] " + message);
    }

    private static void AddError(StringBuilder report, ref int errors, string message)
    {
        errors++;
        report.AppendLine("[ERROR] " + message);
    }
}
#endif
