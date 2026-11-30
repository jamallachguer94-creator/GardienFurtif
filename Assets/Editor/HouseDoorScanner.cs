#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only inventory of door-named objects in the currently loaded scenes.
/// It does not add components, move objects, or modify the scene.
/// </summary>
public sealed class HouseDoorScanner : EditorWindow
{
    private sealed class DoorCandidate
    {
        public GameObject Target;
        public string SceneName;
        public string HierarchyPath;
        public string ObjectName;
        public string Structure;
        public Vector3 WorldPosition;
        public Vector3 BoundsSize;
        public bool LooksLikeLod;
    }

    private readonly List<DoorCandidate> candidates = new List<DoorCandidate>();
    private Vector2 scrollPosition;
    private string scanSummary = "No scan performed yet.";

    [MenuItem("Tools/Gardien Furtif/House/01 - Scan Door Objects")]
    public static void OpenWindow()
    {
        HouseDoorScanner window = GetWindow<HouseDoorScanner>("House Door Scanner");
        window.minSize = new Vector2(620f, 420f);
        window.ScanLoadedScenes();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("House Door Scanner", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Read-only scan. Finds scene objects whose names contain 'Door'. " +
            "Window and handle objects are excluded. LOD variants are listed but marked, " +
            "so they are not mistaken for separate usable doors.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan Current Scene(s)", GUILayout.Height(28f)))
            ScanLoadedScenes();

        using (new EditorGUI.DisabledScope(candidates.Count == 0))
        {
            if (GUILayout.Button("Copy Full Report", GUILayout.Height(28f)))
                CopyReport();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.LabelField(scanSummary, EditorStyles.miniBoldLabel);
        EditorGUILayout.Space(4f);

        if (candidates.Count == 0)
            return;

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        for (int i = 0; i < candidates.Count; i++)
        {
            DoorCandidate candidate = candidates[i];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField((i + 1).ToString("00") + ". " + candidate.ObjectName, EditorStyles.boldLabel);
                if (candidate.LooksLikeLod)
                    GUILayout.Label("LOD / variant", EditorStyles.miniLabel, GUILayout.Width(85f));

                using (new EditorGUI.DisabledScope(candidate.Target == null))
                {
                    if (GUILayout.Button("Select", GUILayout.Width(62f)))
                    {
                        Selection.activeGameObject = candidate.Target;
                        EditorGUIUtility.PingObject(candidate.Target);
                        SceneView sceneView = SceneView.lastActiveSceneView;
                        if (sceneView != null)
                            sceneView.FrameSelected();
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField("Hierarchy", candidate.HierarchyPath, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField("Scene", candidate.SceneName);
                EditorGUILayout.LabelField("Structure", candidate.Structure);
                EditorGUILayout.LabelField("World position", FormatVector(candidate.WorldPosition));
                EditorGUILayout.LabelField("Approx. bounds size", FormatVector(candidate.BoundsSize));
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void ScanLoadedScenes()
    {
        candidates.Clear();
        int scannedScenes = 0;

        for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
        {
            Scene scene = SceneManager.GetSceneAt(sceneIndex);
            if (!scene.IsValid() || !scene.isLoaded)
                continue;

            scannedScenes++;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                ScanHierarchy(roots[i].transform, scene.name);
        }

        candidates.Sort((a, b) => string.Compare(a.HierarchyPath, b.HierarchyPath, StringComparison.OrdinalIgnoreCase));
        scanSummary = "Scanned " + scannedScenes + " loaded scene(s). Found " +
                      candidates.Count + " door-named candidate object(s).";
        Repaint();

        Debug.Log("[Gardien Furtif] " + scanSummary +
                  " Use Tools > Gardien Furtif > House > 01 - Scan Door Objects to inspect and select candidates.");
    }

    private void ScanHierarchy(Transform current, string sceneName)
    {
        if (current == null)
            return;

        string lowerName = current.name.ToLowerInvariant();
        bool isDoorNamed = lowerName.Contains("door") && lowerName != "doors";
        bool isExcludedPart = lowerName.Contains("window") ||
                              lowerName.Contains("handle") ||
                              lowerName.Contains("hinge");

        if (isDoorNamed && !isExcludedPart)
            AddCandidate(current, sceneName);

        for (int i = 0; i < current.childCount; i++)
            ScanHierarchy(current.GetChild(i), sceneName);
    }

    private void AddCandidate(Transform target, string sceneName)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        int directRendererCount = target.GetComponents<Renderer>().Length;
        int childRendererCount = Mathf.Max(0, renderers.Length - directRendererCount);

        string structure;
        if (directRendererCount > 0 && childRendererCount > 0)
            structure = "Renderer on this object + " + childRendererCount + " renderer(s) below";
        else if (directRendererCount > 0)
            structure = "Renderer on this object";
        else if (childRendererCount > 0)
            structure = "Container/group with " + childRendererCount + " renderer(s) below";
        else
            structure = "No renderer found on this object or its children";

        Bounds bounds = new Bounds(target.position, Vector3.zero);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
        }

        string lower = target.name.ToLowerInvariant();
        bool looksLikeLod = lower.Contains("_lod") ||
                            lower.EndsWith("_0") ||
                            lower.EndsWith("_1") ||
                            lower.EndsWith("_2");

        candidates.Add(new DoorCandidate
        {
            Target = target.gameObject,
            SceneName = sceneName,
            HierarchyPath = BuildHierarchyPath(target),
            ObjectName = target.name,
            Structure = structure,
            WorldPosition = target.position,
            BoundsSize = hasBounds ? bounds.size : Vector3.zero,
            LooksLikeLod = looksLikeLod
        });
    }

    private static string BuildHierarchyPath(Transform target)
    {
        string path = target.name;
        Transform parent = target.parent;

        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }

        return path;
    }

    private void CopyReport()
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine("Gardien Furtif - House Door Scan");
        report.AppendLine(scanSummary);
        report.AppendLine();

        for (int i = 0; i < candidates.Count; i++)
        {
            DoorCandidate candidate = candidates[i];
            report.AppendLine((i + 1).ToString("00") + ". " + candidate.ObjectName);
            report.AppendLine("   Scene: " + candidate.SceneName);
            report.AppendLine("   Hierarchy: " + candidate.HierarchyPath);
            report.AppendLine("   Structure: " + candidate.Structure);
            report.AppendLine("   World position: " + FormatVector(candidate.WorldPosition));
            report.AppendLine("   Approx. bounds size: " + FormatVector(candidate.BoundsSize));
            report.AppendLine("   LOD / variant: " + (candidate.LooksLikeLod ? "Yes - verify grouping" : "Not flagged"));
            report.AppendLine();
        }

        EditorGUIUtility.systemCopyBuffer = report.ToString();
        EditorUtility.DisplayDialog("Door Scan", "The full door scan report was copied to the clipboard.", "OK");
    }

    private static string FormatVector(Vector3 value)
    {
        return "(" + value.x.ToString("F2") + ", " +
               value.y.ToString("F2") + ", " +
               value.z.ToString("F2") + ")";
    }
}
#endif
