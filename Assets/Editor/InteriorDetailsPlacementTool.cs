#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds a small, reversible decorative pass to the six existing apartment dining tables.
/// Existing FOB furniture and third-party prefab source files are never modified.
/// </summary>
public static class InteriorDetailsPlacementTool
{
    private const string BuildingName = "FOB_LOD";
    private const string GeneratedRootName = "InteriorDetails_Generated";
    private const string ReportFolder = "Assets/ProjectDocumentation";
    private const string ReportPath = ReportFolder + "/InteriorDetailsPlacementReport.txt";

    private const string MugPath =
        "Assets/nappin/OfficeEssentialsPack/Prefabs/(Prb)Mug.prefab";
    private const string BookPilePath =
        "Assets/nappin/OfficeEssentialsPack/Prefabs/(Prb)BookPile2.prefab";
    private const string DeskPlantPath =
        "Assets/nappin/OfficeEssentialsPack/Prefabs/(Prb)DeskPlant.prefab";

    private sealed class TableSlot
    {
        public string StageName;
        public Vector3 MugOffset;
        public Vector3 AccentOffset;
        public string AccentPrefabPath;
        public string AccentName;
    }

    private static readonly TableSlot[] Slots =
    {
        new TableSlot {
            StageName = "Stage_0_rightRoom",
            MugOffset = new Vector3(0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(-0.34f, 0f, -0.25f),
            AccentPrefabPath = DeskPlantPath,
            AccentName = "DeskPlant"
        },
        new TableSlot {
            StageName = "Stage_0_leftRoom",
            MugOffset = new Vector3(-0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(0.34f, 0f, -0.25f),
            AccentPrefabPath = BookPilePath,
            AccentName = "BookPile2"
        },
        new TableSlot {
            StageName = "Stage_1_leftRoom",
            MugOffset = new Vector3(-0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(0.34f, 0f, -0.25f),
            AccentPrefabPath = DeskPlantPath,
            AccentName = "DeskPlant"
        },
        new TableSlot {
            StageName = "Stage_1_rightRoom",
            MugOffset = new Vector3(0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(-0.34f, 0f, -0.25f),
            AccentPrefabPath = BookPilePath,
            AccentName = "BookPile2"
        },
        new TableSlot {
            StageName = "Stage_2_leftRoom",
            MugOffset = new Vector3(-0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(0.34f, 0f, -0.25f),
            AccentPrefabPath = BookPilePath,
            AccentName = "BookPile2"
        },
        new TableSlot {
            StageName = "Stage_2_rightRoom",
            MugOffset = new Vector3(0.34f, 0f, 0.25f),
            AccentOffset = new Vector3(-0.34f, 0f, -0.25f),
            AccentPrefabPath = DeskPlantPath,
            AccentName = "DeskPlant"
        }
    };

    [MenuItem("Tools/Gardien Furtif/Interior/01 - Add Light Apartment Details")]
    public static void AddLightApartmentDetails()
    {
        GameObject building = GameObject.Find(BuildingName);
        if (building == null)
        {
            EditorUtility.DisplayDialog("Interior Details",
                "Could not find '" + BuildingName + "' in the active scene. No changes were made.",
                "OK");
            return;
        }

        Transform[] tables = new Transform[Slots.Length];
        List<string> missingTables = new List<string>();
        for (int i = 0; i < Slots.Length; i++)
        {
            tables[i] = building.transform.Find("Props/" + Slots[i].StageName + "/Table_1");
            if (tables[i] == null)
                missingTables.Add(Slots[i].StageName + "/Table_1");
        }

        if (missingTables.Count > 0)
        {
            EditorUtility.DisplayDialog("Interior Details",
                "The expected table hierarchy could not be found:\n" +
                string.Join("\n", missingTables.ToArray()) +
                "\n\nNo furniture was added. Please re-export the building report before retrying.",
                "OK");
            return;
        }

        GameObject mugPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MugPath);
        if (mugPrefab == null)
        {
            EditorUtility.DisplayDialog("Interior Details",
                "Could not load the Mug prefab. Check that Office Pack - Free is imported at:\n" + MugPath,
                "OK");
            return;
        }

        for (int i = 0; i < Slots.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Slots[i].AccentPrefabPath) == null)
            {
                EditorUtility.DisplayDialog("Interior Details",
                    "Could not load '" + Slots[i].AccentName + "' at:\n" +
                    Slots[i].AccentPrefabPath + "\n\nNo furniture was added.",
                    "OK");
                return;
            }
        }

        GameObject existingRoot = GameObject.Find(GeneratedRootName);
        if (existingRoot != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Rebuild Generated Interior Details",
                "A previous '" + GeneratedRootName + "' group exists. Replace only this generated group? " +
                "The original building and furniture will remain untouched.",
                "Replace Generated Details",
                "Cancel");
            if (!replace) return;
        }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Light Apartment Details");

        if (existingRoot != null)
            Undo.DestroyObjectImmediate(existingRoot);

        GameObject root = new GameObject(GeneratedRootName);
        Undo.RegisterCreatedObjectUndo(root, "Create Interior Details Group");

        StringBuilder report = new StringBuilder(4096);
        report.AppendLine("GARDIEN FURTIF - GENERATED INTERIOR DETAILS");
        report.AppendLine("Scene: " + SceneManager.GetActiveScene().name);
        report.AppendLine("Generated root: " + GeneratedRootName);
        report.AppendLine("Only small decor props were added to existing dining tables.");
        report.AppendLine("Original FOB_LOD furniture and source prefabs were not modified.");
        report.AppendLine();

        int placed = 0;
        int skipped = 0;

        for (int i = 0; i < Slots.Length; i++)
        {
            Transform table = tables[i];
            Renderer tableRenderer = GetMainRenderer(table);
            if (tableRenderer == null)
            {
                report.AppendLine("SKIPPED " + Slots[i].StageName + ": no renderer on Table_1.");
                skipped += 2;
                continue;
            }

            Bounds tableBounds = tableRenderer.bounds;
            float tableTopY = tableBounds.max.y + 0.015f;
            Vector3 tableCenter = tableBounds.center;

            GameObject mug = CreateOnTable(
                mugPrefab,
                root.transform,
                "Mug_" + Slots[i].StageName,
                tableCenter + Slots[i].MugOffset,
                tableTopY,
                tableBounds);

            if (mug != null)
            {
                placed++;
                report.AppendLine("PLACED Mug | " + Slots[i].StageName +
                    " | Position=" + mug.transform.position.ToString("F3"));
            }
            else
            {
                skipped++;
                report.AppendLine("SKIPPED Mug | " + Slots[i].StageName +
                    " | Could not place it safely on the table.");
            }

            GameObject accentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Slots[i].AccentPrefabPath);
            GameObject accent = CreateOnTable(
                accentPrefab,
                root.transform,
                Slots[i].AccentName + "_" + Slots[i].StageName,
                tableCenter + Slots[i].AccentOffset,
                tableTopY,
                tableBounds);

            if (accent != null)
            {
                placed++;
                report.AppendLine("PLACED " + Slots[i].AccentName + " | " + Slots[i].StageName +
                    " | Position=" + accent.transform.position.ToString("F3"));
            }
            else
            {
                skipped++;
                report.AppendLine("SKIPPED " + Slots[i].AccentName + " | " + Slots[i].StageName +
                    " | Could not place it safely on the table.");
            }
        }

        report.AppendLine();
        report.AppendLine("Placed decor objects: " + placed);
        report.AppendLine("Skipped decor objects: " + skipped);
        report.AppendLine("Generated group can be removed without changing the building prefab.");

        Directory.CreateDirectory(ReportFolder);
        File.WriteAllText(ReportPath, report.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = root;

        EditorUtility.DisplayDialog("Interior Details Added",
            "Generated decor group: " + GeneratedRootName + "\n\n" +
            "Placed: " + placed + "\nSkipped: " + skipped + "\n\n" +
            "A report was saved to:\n" + ReportPath + "\n\n" +
            "The original FOB_LOD furniture and source prefabs were not changed.",
            "OK");
        EditorUtility.RevealInFinder(ReportPath);
    }

    [MenuItem("Tools/Gardien Furtif/Interior/02 - Remove Generated Interior Details")]
    public static void RemoveGeneratedInteriorDetails()
    {
        GameObject root = GameObject.Find(GeneratedRootName);
        if (root == null)
        {
            EditorUtility.DisplayDialog("Interior Details",
                "No generated interior details were found.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Remove Generated Interior Details",
            "Remove only '" + GeneratedRootName + "'? Original building furniture will not be changed.",
            "Remove Generated Details",
            "Cancel"))
            return;

        Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static Renderer GetMainRenderer(Transform table)
    {
        Renderer own = table.GetComponent<Renderer>();
        if (own != null) return own;

        Renderer[] renderers = table.GetComponentsInChildren<Renderer>(true);
        return renderers.Length > 0 ? renderers[0] : null;
    }

    private static GameObject CreateOnTable(
        GameObject prefab,
        Transform parent,
        string objectName,
        Vector3 targetCenter,
        float tableTopY,
        Bounds tableBounds)
    {
        if (prefab == null) return null;

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene()) as GameObject;
        if (instance == null)
            instance = UnityEngine.Object.Instantiate(prefab);

        if (instance == null) return null;

        Undo.RegisterCreatedObjectUndo(instance, "Add " + objectName);
        instance.name = objectName;
        instance.transform.SetParent(parent, true);
        instance.transform.rotation = Quaternion.identity;

        Bounds itemBounds;
        if (!TryGetRendererBounds(instance, out itemBounds))
        {
            Undo.DestroyObjectImmediate(instance);
            return null;
        }

        float maxFootprint = Mathf.Max(itemBounds.size.x, itemBounds.size.z);
        if (maxFootprint > 0.56f)
        {
            float scaleFactor = 0.56f / maxFootprint;
            if (scaleFactor < 0.65f)
            {
                Undo.DestroyObjectImmediate(instance);
                return null;
            }

            instance.transform.localScale *= scaleFactor;
            if (!TryGetRendererBounds(instance, out itemBounds))
            {
                Undo.DestroyObjectImmediate(instance);
                return null;
            }
        }

        float halfX = tableBounds.extents.x - itemBounds.extents.x - 0.08f;
        float halfZ = tableBounds.extents.z - itemBounds.extents.z - 0.08f;
        if (halfX < 0.05f || halfZ < 0.05f)
        {
            Undo.DestroyObjectImmediate(instance);
            return null;
        }

        targetCenter.x = Mathf.Clamp(targetCenter.x, tableBounds.center.x - halfX, tableBounds.center.x + halfX);
        targetCenter.z = Mathf.Clamp(targetCenter.z, tableBounds.center.z - halfZ, tableBounds.center.z + halfZ);

        Vector3 delta = new Vector3(
            targetCenter.x - itemBounds.center.x,
            tableTopY - itemBounds.min.y,
            targetCenter.z - itemBounds.center.z);

        instance.transform.position += delta;
        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static bool TryGetRendererBounds(GameObject root, out Bounds result)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        result = new Bounds(root.transform.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;

            if (!found)
            {
                result = renderer.bounds;
                found = true;
            }
            else
            {
                result.Encapsulate(renderer.bounds);
            }
        }
        return found;
    }
}
#endif
