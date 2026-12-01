#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds PlayerFlashlight to the camera controller in the dedicated AI test scene.
/// It does not edit the original Office_Heist scene.
/// </summary>
public static class PlayerFlashlightSetupEditor
{
    private const string TargetSceneName = "Office_Heist_AI_Test";

    [MenuItem("Tools/Gardien Furtif/Player/Setup Player Flashlight (AI Test)")]
    public static void SetupPlayerFlashlight()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Player Flashlight",
                "Stop Play Mode before adding the flashlight.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != TargetSceneName)
        {
            EditorUtility.DisplayDialog("Player Flashlight",
                "Open Office_Heist_AI_Test first.\n\n" +
                "The original Office_Heist scene is deliberately protected.", "OK");
            return;
        }

        PlayerCameraController cameraController = FindSceneComponent<PlayerCameraController>(scene);
        if (cameraController == null)
        {
            EditorUtility.DisplayDialog("Player Flashlight",
                "No PlayerCameraController was found in this scene.\n\n" +
                "Make sure the player's Main Camera is present.", "OK");
            return;
        }

        PlayerFlashlight flashlight = cameraController.GetComponent<PlayerFlashlight>();
        if (flashlight == null)
            flashlight = Undo.AddComponent<PlayerFlashlight>(cameraController.gameObject);

        Undo.RecordObject(flashlight, "Configure Player Flashlight");
        flashlight.Initialize(cameraController);
        flashlight.startOn = false;
        flashlight.toggleKey = KeyCode.F;
        flashlight.range = 20f;
        flashlight.spotAngle = 48f;
        flashlight.lightIntensity = 5f;
        EditorUtility.SetDirty(flashlight);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = cameraController.gameObject;

        Debug.Log("[PlayerFlashlightSetup] Player flashlight added. Press F to toggle it. " +
                  "It follows the right hand in third-person and the camera in first-person.");

        EditorUtility.DisplayDialog("Player Flashlight Ready",
            "The player's flashlight has been configured.\n\n" +
            "1. Save the scene with Ctrl+S.\n" +
            "2. Press Play.\n" +
            "3. Press F to turn the flashlight on or off.\n" +
            "4. Press V to switch camera mode and check the flashlight in both views.\n\n" +
            "The original office scene and guard setup were not changed.",
            "OK");
    }

    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T component = all[i];
            if (component == null) continue;
            if (!component.gameObject.scene.IsValid() || component.gameObject.scene != scene) continue;
            return component;
        }
        return null;
    }
}
#endif
