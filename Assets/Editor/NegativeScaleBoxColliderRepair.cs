#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Replaces unsupported BoxColliders below negatively-scaled FOB_LOD/Props objects
/// with convex MeshColliders using a shared unit cube. The proxy is placed as a child
/// at the original BoxCollider center and scaled to its original size, preserving
/// the shape, trigger state, material, contact offset, layer, and attached Rigidbody.
/// The original BoxCollider is retained but disabled so the operation is reversible.
/// </summary>
public static class NegativeScaleBoxColliderRepair
{
    private const string BuildingRootName = "FOB_LOD";
    private const string PropsRootName = "Props";
    private const string GeneratedFolder = "Assets/Generated/Physics";
    private const string UnitCubeAssetPath = GeneratedFolder + "/GF_UnitCubeConvex.asset";
    private const string ProxyPrefix = "__GF_ConvexBoxProxy_";

    // When true, results go to the Console instead of modal dialogs (for batch/automation use).
    private static bool quiet;

    /// <summary>Runs the repair without any dialog, for automation and batch mode.</summary>
    public static void RepairNegativeScaleBoxCollidersSilently()
    {
        quiet = true;
        try { RepairNegativeScaleBoxColliders(); }
        finally { quiet = false; }
    }

    private static void ShowDialog(string title, string message)
    {
        if (quiet) Debug.Log("[" + title + "] " + message);
        else EditorUtility.DisplayDialog(title, message, "OK");
    }

    [MenuItem("Tools/Gardien Furtif/Diagnostics/01 - Repair Negative-Scale BoxColliders")]
    public static void RepairNegativeScaleBoxColliders()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        Transform propsRoot = buildingRoot != null
            ? buildingRoot.transform.Find(PropsRootName)
            : null;

        if (propsRoot == null)
        {
            ShowDialog(
                "Negative-Scale Collider Repair",
                "Could not find FOB_LOD/Props in the active scene. Nothing was changed.");
            return;
        }

        Mesh unitCube = LoadOrCreateUnitCube();
        if (unitCube == null)
        {
            ShowDialog(
                "Negative-Scale Collider Repair",
                "Could not create or load the shared convex cube mesh. Nothing was changed.");
            return;
        }

        BoxCollider[] colliders = propsRoot.GetComponentsInChildren<BoxCollider>(true);
        int repaired = 0;
        int alreadyRepaired = 0;
        int skipped = 0;
        List<string> report = new List<string>();

        for (int i = 0; i < colliders.Length; i++)
        {
            BoxCollider box = colliders[i];
            if (box == null ||
                (!HasNegativeScaleInHierarchy(box.transform) && !HasNegativeSize(box.size)))
                continue;

            string proxyName = ProxyPrefix + i.ToString("D3");
            Transform existingProxy = box.transform.Find(proxyName);

            if (existingProxy != null)
            {
                MeshCollider existingMeshCollider = existingProxy.GetComponent<MeshCollider>();
                if (existingMeshCollider != null)
                {
                    if (box.enabled)
                    {
                        Undo.RecordObject(box, "Disable Unsupported Negative-Scale BoxCollider");
                        box.enabled = false;
                        EditorUtility.SetDirty(box);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                    }
                    alreadyRepaired++;
                    continue;
                }
            }

            if (!box.enabled)
            {
                skipped++;
                continue;
            }

            try
            {
                Undo.RecordObject(box, "Replace Negative-Scale BoxCollider");
                bool wasEnabled = box.enabled;
                bool wasTrigger = box.isTrigger;
                PhysicsMaterial material = box.sharedMaterial;
                float contactOffset = box.contactOffset;
                Vector3 center = box.center;
                Vector3 size = Abs(box.size);
                int layer = box.gameObject.layer;

                GameObject proxy = new GameObject(proxyName);
                Undo.RegisterCreatedObjectUndo(proxy, "Create Convex BoxCollider Proxy");
                proxy.layer = layer;
                proxy.transform.SetParent(box.transform, false);
                proxy.transform.localPosition = center;
                proxy.transform.localRotation = Quaternion.identity;
                proxy.transform.localScale = ClampSize(size);

                MeshCollider replacement = Undo.AddComponent<MeshCollider>(proxy);
                replacement.convex = true;
                replacement.sharedMesh = unitCube;
                replacement.sharedMaterial = material;
                replacement.isTrigger = wasTrigger;
                replacement.contactOffset = contactOffset;
                replacement.enabled = wasEnabled;

                box.enabled = false;

                PrefabUtility.RecordPrefabInstancePropertyModifications(box);
                PrefabUtility.RecordPrefabInstancePropertyModifications(proxy.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(replacement);
                EditorUtility.SetDirty(box);
                EditorUtility.SetDirty(proxy);
                EditorUtility.SetDirty(replacement);

                repaired++;
                report.Add(GetHierarchyPath(box.transform));
            }
            catch (Exception exception)
            {
                skipped++;
                Debug.LogError(
                    "[NegativeScaleBoxColliderRepair] Failed on " +
                    GetHierarchyPath(box.transform) + ": " + exception.Message,
                    box);
            }
        }

        if (repaired > 0 || alreadyRepaired > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.SetDirty(buildingRoot);
        }

        string details = repaired > 0
            ? "\n\nConverted objects:\n- " + string.Join("\n- ", report.ToArray())
            : string.Empty;

        ShowDialog(
                "Negative-Scale Collider Repair",
            "Repaired: " + repaired + "\n" +
            "Already repaired: " + alreadyRepaired + "\n" +
            "Skipped: " + skipped + "\n\n" +
            "Original BoxColliders were retained but disabled. Their convex MeshCollider " +
            "proxies preserve the original box center, dimensions, trigger state and physics material." +
            details +
            "\n\nSave the scene with Ctrl+S.");

        Debug.Log(
            "[Gardien Furtif] Negative-scale collider repair: repaired=" + repaired +
            ", already repaired=" + alreadyRepaired + ", skipped=" + skipped);
    }

    private static Mesh LoadOrCreateUnitCube()
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(UnitCubeAssetPath);
        if (mesh != null)
            return mesh;

        Directory.CreateDirectory(GeneratedFolder);
        mesh = new Mesh
        {
            name = "GF_UnitCubeConvex",
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f,  0.5f, -0.5f),
                new Vector3(-0.5f,  0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f,  0.5f),
                new Vector3( 0.5f, -0.5f,  0.5f),
                new Vector3( 0.5f,  0.5f,  0.5f),
                new Vector3(-0.5f,  0.5f,  0.5f)
            },
            triangles = new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5,
                0, 1, 5, 0, 5, 4,
                3, 7, 6, 3, 6, 2
            }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, UnitCubeAssetPath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return AssetDatabase.LoadAssetAtPath<Mesh>(UnitCubeAssetPath);
    }

    private static bool HasNegativeScaleInHierarchy(Transform target)
    {
        for (Transform current = target; current != null; current = current.parent)
        {
            Vector3 scale = current.localScale;
            if (scale.x < 0f || scale.y < 0f || scale.z < 0f)
                return true;
        }
        return false;
    }

    private static bool HasNegativeSize(Vector3 size)
    {
        return size.x < 0f || size.y < 0f || size.z < 0f;
    }

    private static Vector3 Abs(Vector3 value)
    {
        return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }

    private static Vector3 ClampSize(Vector3 value)
    {
        const float minimum = 0.0001f;
        return new Vector3(
            Mathf.Max(minimum, value.x),
            Mathf.Max(minimum, value.y),
            Mathf.Max(minimum, value.z));
    }

    private static string GetHierarchyPath(Transform target)
    {
        string path = target.name;
        while (target.parent != null)
        {
            target = target.parent;
            path = target.name + "/" + path;
        }
        return path;
    }
}
#endif
