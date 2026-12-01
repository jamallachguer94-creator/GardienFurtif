#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds the user's own MP3 footsteps to guards in Office_Heist_AI_Test only.
/// It finds the imported AudioClips by their original file-name fragments.
/// </summary>
public static class GuardFootstepAudioSetupEditor
{
    private const string TargetSceneName = "Office_Heist_AI_Test";
    private const string WalkingFileToken = "walking-sound-effect-272246";
    private const string RunningFileToken = "running-sounds-6003";

    [MenuItem("Tools/Gardien Furtif/Guard AI/Setup Guard Footsteps (My MP3s)")]
    public static void SetupGuardFootsteps()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Guard Footsteps",
                "Stop Play Mode before setting up guard footsteps.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != TargetSceneName)
        {
            EditorUtility.DisplayDialog("Guard Footsteps",
                "Open Office_Heist_AI_Test first. The original Office_Heist scene is protected.", "OK");
            return;
        }

        AudioClip walkingClip = FindAudioClip(WalkingFileToken);
        AudioClip runningClip = FindAudioClip(RunningFileToken);

        if (walkingClip == null || runningClip == null)
        {
            string missing = "";
            if (walkingClip == null)
                missing += "\n- Walking MP3: " + WalkingFileToken;
            if (runningClip == null)
                missing += "\n- Running MP3: " + RunningFileToken;

            EditorUtility.DisplayDialog("MP3 files not found",
                "I could not locate these imported AudioClips in Assets:" + missing +
                "\n\nKeep both files in Assets/Audio/GuardFootsteps, then run this tool again.",
                "OK");
            return;
        }

        MissionManager mission = FindSceneComponent<MissionManager>(scene);
        Transform player = mission != null && mission.player != null
            ? mission.player.transform
            : FindPlayer(scene);

        GuardClassFSM[] allGuards = Resources.FindObjectsOfTypeAll<GuardClassFSM>();
        int guardsFound = 0;
        int componentsAdded = 0;
        int componentsConfigured = 0;

        for (int i = 0; i < allGuards.Length; i++)
        {
            GuardClassFSM guard = allGuards[i];
            if (guard == null || !guard.gameObject.scene.IsValid() ||
                guard.gameObject.scene != scene)
                continue;

            guardsFound++;

            GuardFootstepAudio footsteps = guard.GetComponent<GuardFootstepAudio>();
            if (footsteps == null)
            {
                footsteps = Undo.AddComponent<GuardFootstepAudio>(guard.gameObject);
                componentsAdded++;
            }

            Undo.RecordObject(footsteps, "Assign Custom Guard Footstep MP3s");
            footsteps.Configure(player, walkingClip, runningClip);
            EditorUtility.SetDirty(footsteps);
            componentsConfigured++;
        }

        if (guardsFound == 0)
        {
            EditorUtility.DisplayDialog("No Guards Found",
                "No GuardClassFSM components were found in Office_Heist_AI_Test. Check GuardAI_OfficeIntegration.",
                "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log("[GuardFootstepAudioSetup] Configured " + componentsConfigured +
                  " guards. Walking clip: " + walkingClip.name +
                  "; running clip: " + runningClip.name +
                  "; new components: " + componentsAdded +
                  "; player reference: " + (player != null ? player.name : "Camera/player will be resolved at runtime") +
                  ". Custom MP3s are assigned; no procedural sounds are used.");

        EditorUtility.DisplayDialog("Your Guard Footsteps Are Ready",
            "Configured " + componentsConfigured + " guards using your MP3 files.\n\n" +
            "Walking: " + walkingClip.name + "\n" +
            "Running: " + runningClip.name + "\n\n" +
            "Footsteps play only on the same floor and within 3 m; outside that range they are silent.\n" +
            "Save the test scene with Ctrl+S, then test in Play Mode.",
            "OK");
    }

    private static AudioClip FindAudioClip(string fileNameToken)
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string fileName = System.IO.Path.GetFileNameWithoutExtension(path);
            if (fileName.IndexOf(fileNameToken, System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        return null;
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

        return Camera.main != null ? Camera.main.transform : null;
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
            Transform item = all[i];
            if (item == null || item.name != objectName ||
                !item.gameObject.scene.IsValid() || item.gameObject.scene != scene)
                continue;

            return item.gameObject;
        }

        return null;
    }
}
#endif
