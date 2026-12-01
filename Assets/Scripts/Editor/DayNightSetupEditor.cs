#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds the runtime day/night controller to the active scene without rebuilding
/// the office or changing any mission, player, guard, tree or environment objects.
/// </summary>
public static class DayNightSetupEditor
{
    private const string SystemObjectName = "DayNightSystem";
    private const string OfficeRootName = "OfficeEnvironment_Generated";

    [MenuItem("Tools/Gardien Furtif/Environment/Setup Day Night Toggle")]
    public static void SetupDayNightToggle()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Day / Night",
                "Stop Play Mode before setting up the Day / Night button.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Day / Night",
                "Open the office scene before setting up the Day / Night button.", "OK");
            return;
        }

        GameObject systemObject = FindSceneObject(scene, SystemObjectName);
        if (systemObject == null)
        {
            systemObject = new GameObject(SystemObjectName);
            Undo.RegisterCreatedObjectUndo(systemObject, "Create Day Night System");
        }

        DayNightController controller = systemObject.GetComponent<DayNightController>();
        if (controller == null)
            controller = Undo.AddComponent<DayNightController>(systemObject);

        Light sun = FindSceneSun(scene);
        if (sun == null)
        {
            GameObject sunObject = new GameObject("DayNight_Sun");
            Undo.RegisterCreatedObjectUndo(sunObject, "Create Day Night Sun");
            sunObject.transform.SetParent(systemObject.transform, false);
            sunObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun = Undo.AddComponent<Light>(sunObject);
            sun.type = LightType.Directional;
            sun.intensity = 0.9f;
            sun.color = new Color(1f, 0.94f, 0.82f, 1f);
            sun.shadows = LightShadows.Soft;
        }

        Undo.RecordObject(controller, "Assign Day Night Sun");
        controller.sunLight = sun;
        controller.startAtNight = false;
        controller.createOnScreenButton = true;
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(sun);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = systemObject;

        EditorUtility.DisplayDialog(
            "Day / Night Ready",
            "The Day / Night system has been added to the active scene.\n\n" +
            "1. Save the scene with Ctrl+S.\n" +
            "2. Press Play.\n" +
            "3. Use the top-left button to switch between day and night.\n" +
            "4. You can also press N as a keyboard shortcut.\n\n" +
            "The existing office and interior lights were not rebuilt or deleted.",
            "OK");
    }

    private static Light FindSceneSun(Scene scene)
    {
        Light[] lights = Resources.FindObjectsOfTypeAll<Light>();
        Light firstDirectional = null;
        Light officeDirectional = null;

        GameObject officeRoot = FindSceneObject(scene, OfficeRootName);
        Transform officeTransform = officeRoot != null ? officeRoot.transform : null;

        for (int i = 0; i < lights.Length; i++)
        {
            Light candidate = lights[i];
            if (candidate == null || candidate.type != LightType.Directional ||
                !candidate.gameObject.scene.IsValid() || candidate.gameObject.scene != scene)
                continue;

            if (RenderSettings.sun == candidate)
                return candidate;

            if (officeTransform != null && candidate.transform.IsChildOf(officeTransform))
            {
                if (candidate.name.IndexOf("Directional", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    candidate.name.IndexOf("Sun", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    officeDirectional = candidate;
            }

            if (firstDirectional == null)
                firstDirectional = candidate;
        }

        return officeDirectional != null ? officeDirectional : firstDirectional;
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t.name != objectName) continue;
            if (!t.gameObject.scene.IsValid() || t.gameObject.scene != scene) continue;
            return t.gameObject;
        }
        return null;
    }
}
#endif
