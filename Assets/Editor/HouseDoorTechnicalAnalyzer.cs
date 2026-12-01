#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Read-only technical inspection for one selected imported door group.
/// Collects local mesh bounds, transforms, LOD membership and DoorMech settings.
/// </summary>
public static class HouseDoorTechnicalAnalyzer
{
    [MenuItem("Tools/Gardien Furtif/House/04 - Analyze Selected Door Group")]
    public static void AnalyzeSelectedDoorGroup()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("Door Analyzer", "Select a door group in the Hierarchy first.", "OK");
            return;
        }

        Transform root = selected.transform;
        // When a mesh child such as DoorEntry_R_LOD_0 is selected, climb to
        // its owning LOD group so the report includes all LOD renderers.
        while (root.parent != null &&
               root.GetComponent<LODGroup>() == null &&
               root.parent.name != "Doors")
        {
            root = root.parent;
        }

        if (!root.name.StartsWith("Door", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Door Analyzer", "Selected object is not inside a Door-named hierarchy.", "OK");
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine("Gardien Furtif - Door Technical Analysis");
        report.AppendLine("Selected: " + selected.name);
        report.AppendLine("Analyzed root: " + GetPath(root));
        report.AppendLine("Scene: " + root.gameObject.scene.name);
        report.AppendLine();

        report.AppendLine("[ROOT TRANSFORM]");
        AppendTransform(report, root);
        AppendComponents(report, root.gameObject);
        AppendDoorMechFields(report, root.gameObject);
        AppendLodInfo(report, root.gameObject);
        report.AppendLine();

        report.AppendLine("[DESCENDANT MESHES]");
        Transform[] descendants = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < descendants.Length; i++)
        {
            Transform item = descendants[i];
            if (item == root)
                continue;

            MeshFilter meshFilter = item.GetComponent<MeshFilter>();
            SkinnedMeshRenderer skinned = item.GetComponent<SkinnedMeshRenderer>();
            Renderer renderer = item.GetComponent<Renderer>();

            if (meshFilter == null && skinned == null && renderer == null)
                continue;

            report.AppendLine("Object: " + GetPath(item));
            AppendTransform(report, item);
            AppendComponents(report, item.gameObject);

            if (meshFilter != null)
            {
                Mesh mesh = meshFilter.sharedMesh;
                report.AppendLine("  MeshFilter: " + (mesh != null ? mesh.name : "<null>"));
                if (mesh != null)
                {
                    report.AppendLine("  Mesh.bounds.center (local): " + V(mesh.bounds.center));
                    report.AppendLine("  Mesh.bounds.size (local): " + V(mesh.bounds.size));
                    report.AppendLine("  Vertex count: " + mesh.vertexCount);
                }
            }

            if (skinned != null && skinned.sharedMesh != null)
            {
                report.AppendLine("  SkinnedMesh: " + skinned.sharedMesh.name);
                report.AppendLine("  Mesh.bounds.center (local): " + V(skinned.sharedMesh.bounds.center));
                report.AppendLine("  Mesh.bounds.size (local): " + V(skinned.sharedMesh.bounds.size));
            }

            if (renderer != null)
            {
                report.AppendLine("  Renderer.bounds.center (world): " + V(renderer.bounds.center));
                report.AppendLine("  Renderer.bounds.size (world): " + V(renderer.bounds.size));
                report.AppendLine("  Renderer enabled: " + renderer.enabled);
            }

            report.AppendLine();
        }

        string result = report.ToString();
        EditorGUIUtility.systemCopyBuffer = result;
        Debug.Log(result);
        EditorUtility.DisplayDialog(
            "Door Analysis Complete",
            "Technical report copied to clipboard and written to Console. No scene objects were changed.",
            "OK");
    }

    private static void AppendTransform(StringBuilder report, Transform target)
    {
        report.AppendLine("  Local position: " + V(target.localPosition));
        report.AppendLine("  Local rotation: " + V(target.localEulerAngles));
        report.AppendLine("  Local scale: " + V(target.localScale));
        report.AppendLine("  World position: " + V(target.position));
        report.AppendLine("  World rotation: " + V(target.eulerAngles));
        report.AppendLine("  Active: " + target.gameObject.activeInHierarchy);
        report.AppendLine("  Static: " + target.gameObject.isStatic);
    }

    private static void AppendComponents(StringBuilder report, GameObject target)
    {
        Component[] components = target.GetComponents<Component>();
        string[] names = new string[components.Length];
        for (int i = 0; i < components.Length; i++)
            names[i] = components[i] == null ? "<Missing Script>" : components[i].GetType().Name;

        report.AppendLine("  Components: " + string.Join(", ", names));
    }

    private static void AppendDoorMechFields(StringBuilder report, GameObject target)
    {
        Component[] components = target.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            Component component = components[i];
            if (component == null || component.GetType().Name != "DoorMech")
                continue;

            report.AppendLine("  DoorMech settings:");
            AppendField(report, component, "OpenRotation");
            AppendField(report, component, "CloseRotation");
            AppendField(report, component, "rotSpeed");
            AppendField(report, component, "doorBool");
        }
    }

    private static void AppendField(StringBuilder report, Component component, string fieldName)
    {
        FieldInfo field = component.GetType().GetField(
            fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        if (field == null)
        {
            report.AppendLine("    " + fieldName + ": <not found>");
            return;
        }

        object value = field.GetValue(component);
        report.AppendLine("    " + fieldName + ": " + (value != null ? value.ToString() : "<null>"));
    }

    private static void AppendLodInfo(StringBuilder report, GameObject target)
    {
        LODGroup group = target.GetComponent<LODGroup>();
        if (group == null)
        {
            report.AppendLine("  LODGroup: <none>");
            return;
        }

        report.AppendLine("  LODGroup size: " + group.size);
        LOD[] levels = group.GetLODs();
        report.AppendLine("  LOD levels: " + levels.Length);

        for (int i = 0; i < levels.Length; i++)
        {
            report.AppendLine("    LOD " + i + " transition: " + levels[i].screenRelativeTransitionHeight);
            Renderer[] renderers = levels[i].renderers;
            for (int r = 0; r < renderers.Length; r++)
                report.AppendLine("      Renderer: " +
                    (renderers[r] != null ? GetPath(renderers[r].transform) : "<null>"));
        }
    }

    private static string GetPath(Transform target)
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

    private static string V(Vector3 value)
    {
        return "(" + value.x.ToString("F5") + ", " +
               value.y.ToString("F5") + ", " +
               value.z.ToString("F5") + ")";
    }
}
#endif
