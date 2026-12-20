using UnityEditor;
using UnityEngine;

// The "(FREE) Ground Textures" pack ships URP/Lit materials, but this project uses the
// Built-in render pipeline, so those materials render pink. This tool switches every
// broken material to the Built-in Standard shader and keeps its albedo, normal map,
// colour, smoothness and tiling. It runs once by itself after the pack is imported and
// can be run again from Tools > Gardien Furtif.
[InitializeOnLoad]
public static class UrpMaterialToBuiltInConverter
{
    private const string MenuPath = "Tools/Gardien Furtif/Fix Pink URP Materials (Built-in)";

    static UrpMaterialToBuiltInConverter()
    {
        // Wait until the editor is idle (no compile, no import), then fix silently once.
        EditorApplication.update += RunWhenIdle;
    }

    private static void RunWhenIdle()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= RunWhenIdle;
        ConvertAll(false);
    }

    // Also fix right after the Ground Textures pack (or any material) is imported.
    private class ImportWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (!path.EndsWith(".mat")) continue;
                EditorApplication.update -= RunWhenIdle;
                EditorApplication.update += RunWhenIdle;
                return;
            }
        }
    }

    [MenuItem(MenuPath)]
    private static void ConvertFromMenu()
    {
        int count = ConvertAll(true);
        EditorUtility.DisplayDialog("GardienFurtif", count == 0
            ? "No pink URP materials found."
            : "Converted " + count + " material(s) to the Built-in Standard shader.", "OK");
    }

    private static int ConvertAll(bool verbose)
    {
        // Only needed when the project runs on the Built-in pipeline.
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) return 0;

        Shader standard = Shader.Find("Standard");
        if (standard == null) return 0;

        int converted = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || !IsBroken(mat)) continue;

            // Read the URP values from the saved properties before the shader changes.
            SerializedObject so = new SerializedObject(mat);
            Texture baseMap = ReadTexture(so, "_BaseMap", out Vector2 scale, out Vector2 offset);
            Texture bumpMap = ReadTexture(so, "_BumpMap", out _, out _);
            Color baseColor = ReadColor(so, "_BaseColor", Color.white);
            float smoothness = ReadFloat(so, "_Smoothness", 0.2f);

            Undo.RecordObject(mat, "Convert URP material");
            mat.shader = standard;
            if (baseMap != null)
            {
                mat.SetTexture("_MainTex", baseMap);
                mat.SetTextureScale("_MainTex", scale);
                mat.SetTextureOffset("_MainTex", offset);
            }
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Glossiness", smoothness);
            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            converted++;
            if (verbose) Debug.Log("[GardienFurtif] Converted URP material to Standard: " + path, mat);
        }

        if (converted > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[GardienFurtif] Converted " + converted + " pink URP material(s) to the Built-in Standard shader.");
        }
        return converted;
    }

    private static bool IsBroken(Material mat)
    {
        Shader s = mat.shader;
        return s == null || s.name == "Hidden/InternalErrorShader" || s.name.StartsWith("Universal Render Pipeline/");
    }

    private static Texture ReadTexture(SerializedObject so, string name, out Vector2 scale, out Vector2 offset)
    {
        scale = Vector2.one;
        offset = Vector2.zero;
        SerializedProperty list = so.FindProperty("m_SavedProperties.m_TexEnvs");
        if (list == null) return null;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("first").stringValue != name) continue;
            SerializedProperty value = entry.FindPropertyRelative("second");
            scale = value.FindPropertyRelative("m_Scale").vector2Value;
            offset = value.FindPropertyRelative("m_Offset").vector2Value;
            return value.FindPropertyRelative("m_Texture").objectReferenceValue as Texture;
        }
        return null;
    }

    private static Color ReadColor(SerializedObject so, string name, Color fallback)
    {
        SerializedProperty list = so.FindProperty("m_SavedProperties.m_Colors");
        if (list == null) return fallback;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("first").stringValue == name)
                return entry.FindPropertyRelative("second").colorValue;
        }
        return fallback;
    }

    private static float ReadFloat(SerializedObject so, string name, float fallback)
    {
        SerializedProperty list = so.FindProperty("m_SavedProperties.m_Floats");
        if (list == null) return fallback;
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("first").stringValue == name)
                return entry.FindPropertyRelative("second").floatValue;
        }
        return fallback;
    }
}
