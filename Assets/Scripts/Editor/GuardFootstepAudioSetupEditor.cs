#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds proximity-aware footsteps to all guards in Office_Heist_AI_Test only.
/// The original Office_Heist scene and the source guard prefab are untouched.
/// </summary>
public static class GuardFootstepAudioSetupEditor
{
    private const string TargetSceneName = "Office_Heist_AI_Test";
    private const string GuardRootName = "GuardAI_OfficeIntegration";

    [MenuItem("Tools/Gardien Furtif/Guard AI/Setup Guard Footsteps (AI Test)")]
    public static void SetupGuardFootsteps()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Guard Footsteps",
                "Stop Play Mode before adding guard footsteps.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != TargetSceneName)
        {
            EditorUtility.DisplayDialog("Guard Footsteps",
                "Open Office_Heist_AI_Test first.\n\n" +
                "The original Office_Heist scene is deliberately protected.", "OK");
            return;
        }

        MissionManager mission = FindSceneComponent<MissionManager>(scene);
        Transform player = mission != null && mission.player != null
            ? mission.player.transform
            : FindPlayer(scene);

        GuardClassFSM[] allGuards = Resources.FindObjectsOfTypeAll<GuardClassFSM>();
        int guardsFound = 0;
        int componentsAdded = 0;
        int componentsUpdated = 0;

        for (int i = 0; i < allGuards.Length; i++)
        {
            GuardClassFSM guard = allGuards[i];
            if (guard == null || !guard.gameObject.scene.IsValid() ||
                guard.gameObject.scene != scene)
                continue;

            guardsFound++;

            GuardFootstepAudio footstep = guard.GetComponent<GuardFootstepAudio>();
            if (footstep == null)
            {
                footstep = Undo.AddComponent<GuardFootstepAudio>(guard.gameObject);
                componentsAdded++;
            }
            else
            {
                componentsUpdated++;
            }

            Undo.RecordObject(footstep, "Configure Guard Footstep Audio");
            footstep.SetPlayer(player);
            footstep.fullVolumeDistance = 3f;
            footstep.maximumAudibleDistance = 24f;
            footstep.maximumVolume = 0.82f;
            footstep.walkingStepInterval = 0.56f;
            footstep.runningStepInterval = 0.36f;
            footstep.minimumMovementSpeed = 0.22f;
            footstep.runningSpeed = 3.15f;
            EditorUtility.SetDirty(footstep);
        }

        if (guardsFound == 0)
        {
            EditorUtility.DisplayDialog("No Guards Found",
                "No GuardClassFSM components were found in the active test scene.\n\n" +
                "Make sure GuardAI_OfficeIntegration is present and expanded in the Hierarchy.",
                "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = FindSceneObject(scene, GuardRootName);

        Debug.Log("[GuardFootstepAudioSetup] Guards found: " + guardsFound +
                  "; footsteps added: " + componentsAdded +
                  "; footsteps updated: " + componentsUpdated +
                  "; player reference: " + (player != null ? player.name : "will auto-resolve at runtime") +
                  ". Footsteps fade with player distance.");

        EditorUtility.DisplayDialog(
            "Guard Footsteps Ready",
            "Footstep audio has been configured for " + guardsFound + " guards.\n\n" +
            "• Close (0–3 m): clear footsteps\n" +
            "• Mid-range (3–24 m): gradually quieter\n" +
            "• Beyond 24 m: inaudible\n" +
            "• Walking and running use different step intervals\n\n" +
            "The footsteps start only while a guard is moving.\n\n" +
            "Save the scene with Ctrl+S, then test in Play Mode.",
            "OK");
    }

    private static Transform FindPlayer(Scene scene)
    {
        GameObject player = FindSceneObject(scene, "Ch32_Player");
        if (player != null)
            return player.transform;

        try
        {
            GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
            if (taggedPlayer != null && taggedPlayer.scene == scene)
                return taggedPlayer.transform;
        }
        catch (UnityException) { }

        return null;
    }

    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T component = all[i];
            if (component == null || !component.gameObject.scene.IsValid() ||
                component.gameObject.scene != scene)
                continue;
            return component;
        }
        return null;
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t.name != objectName ||
                !t.gameObject.scene.IsValid() || t.gameObject.scene != scene)
                continue;
            return t.gameObject;
        }
        return null;
    }
}
#endif
