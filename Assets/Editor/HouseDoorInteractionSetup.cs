#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Creates interactive copies of the building door leaves found under FOB_LOD/Doors.
/// Original imported-model door objects are preserved but hidden after successful setup.
/// The new moving visual copies live outside the imported model hierarchy.
/// </summary>
public static class HouseDoorInteractionSetup
{
    private const string BuildingRootName = "FOB_LOD";
    private const string DoorsContainerName = "Doors";
    private const string GeneratedRootName = "HouseInteractiveDoors_Generated";

    // Automatic setup disabled: use the manual workflow after restoring original doors.
    public static void MakeHouseDoorsInteractive()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        if (buildingRoot == null)
        {
            EditorUtility.DisplayDialog(
                "House Doors",
                "Could not find FOB_LOD in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        Transform doorsContainer = buildingRoot.transform.Find(DoorsContainerName);
        if (doorsContainer == null)
        {
            EditorUtility.DisplayDialog(
                "House Doors",
                "Could not find FOB_LOD/Doors in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        if (typeof(DoorInteractable) == null)
        {
            EditorUtility.DisplayDialog("House Doors", "DoorInteractable script is missing. Nothing was changed.", "OK");
            return;
        }

        GameObject generatedRoot = GameObject.Find(GeneratedRootName);
        if (generatedRoot == null)
        {
            generatedRoot = new GameObject(GeneratedRootName);
            Undo.RegisterCreatedObjectUndo(generatedRoot, "Create House Interactive Doors Root");
        }

        var existingDoorNames = new HashSet<string>(StringComparer.Ordinal);
        DoorInteractable[] existing = generatedRoot.GetComponentsInChildren<DoorInteractable>(true);
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i] != null)
                existingDoorNames.Add(existing[i].gameObject.name);
        }

        int added = 0;
        int skipped = 0;
        int failed = 0;

        // Only direct children of FOB_LOD/Doors are considered. Their LOD0/LOD1
        // renderers are kept together as one visible door assembly.
        for (int i = 0; i < doorsContainer.childCount; i++)
        {
            Transform source = doorsContainer.GetChild(i);
            if (source == null || !IsBuildingDoorGroup(source))
                continue;

            string interactiveName = source.name + "_InteractiveDoor";
            if (existingDoorNames.Contains(interactiveName))
            {
                skipped++;
                continue;
            }

            Renderer[] renderers = source.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                skipped++;
                continue;
            }

            Bounds bounds;
            if (!TryGetCombinedBounds(renderers, out bounds))
            {
                skipped++;
                continue;
            }

            bool widthAlongX = bounds.size.x >= bounds.size.z;
            float width = widthAlongX ? bounds.size.x : bounds.size.z;
            float depth = widthAlongX ? bounds.size.z : bounds.size.x;
            float height = bounds.size.y;

            if (width < 0.7f || height < 1.3f || height > 4.5f)
            {
                Debug.LogWarning("[HouseDoorInteractionSetup] Skipped unusual door dimensions: " +
                                 source.name + " size=" + bounds.size);
                skipped++;
                continue;
            }

            GameObject visualCopy = null;
            GameObject doorRoot = null;

            try
            {
                // Clone only the visual door assembly. This avoids restructuring
                // children of the imported FOB_LOD model prefab.
                visualCopy = UnityEngine.Object.Instantiate(source.gameObject);
                visualCopy.name = source.name + "_InteractiveVisual";
                Undo.RegisterCreatedObjectUndo(visualCopy, "Create Interactive Door Visual");

                GameObject clonePrefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(visualCopy);
                if (clonePrefabRoot == buildingRoot)
                {
                    throw new InvalidOperationException(
                        "The copied door remained linked to the original FOB_LOD prefab hierarchy.");
                }

                if (clonePrefabRoot != null)
                {
                    PrefabUtility.UnpackPrefabInstance(
                        clonePrefabRoot,
                        PrefabUnpackMode.Completely,
                        InteractionMode.AutomatedAction);
                }

                Vector3 doorBottomCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

                doorRoot = new GameObject(interactiveName);
                Undo.RegisterCreatedObjectUndo(doorRoot, "Create Interactive Door");
                doorRoot.transform.SetParent(generatedRoot.transform, true);
                doorRoot.transform.SetPositionAndRotation(doorBottomCenter, Quaternion.identity);
                doorRoot.transform.localScale = Vector3.one;

                Transform hinge = new GameObject("Hinge").transform;
                Undo.RegisterCreatedObjectUndo(hinge.gameObject, "Create Door Hinge");
                hinge.SetParent(doorRoot.transform, false);

                bool hingeAtPositiveEdge = source.name.StartsWith("DoorEntry_L", StringComparison.Ordinal);
                // Make the two entrance leaves swing away from their shared center.
                if (source.name.StartsWith("DoorEntry_R", StringComparison.Ordinal))
                    hingeAtPositiveEdge = false;

                float hingeSign = hingeAtPositiveEdge ? 1f : -1f;
                hinge.localPosition = widthAlongX
                    ? new Vector3(hingeSign * width * 0.5f, 0f, 0f)
                    : new Vector3(0f, 0f, hingeSign * width * 0.5f);

                visualCopy.transform.SetParent(hinge, true);

                // The visual clone supplies appearance only. A simple box collider
                // attached to the hinge supplies reliable physical blocking.
                Collider[] copiedColliders = visualCopy.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < copiedColliders.Length; c++)
                    copiedColliders[c].enabled = false;

                BoxCollider leafCollider = hinge.gameObject.AddComponent<BoxCollider>();
                float colliderDepth = Mathf.Max(0.12f, depth + 0.04f);
                leafCollider.size = widthAlongX
                    ? new Vector3(width, height, colliderDepth)
                    : new Vector3(colliderDepth, height, width);
                leafCollider.center = widthAlongX
                    ? new Vector3(-hingeSign * width * 0.5f, height * 0.5f, 0f)
                    : new Vector3(0f, height * 0.5f, -hingeSign * width * 0.5f);

                // Make moving visual objects non-static.
                Transform[] visualTransforms = visualCopy.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < visualTransforms.Length; t++)
                    visualTransforms[t].gameObject.isStatic = false;

                doorRoot.isStatic = false;
                hinge.gameObject.isStatic = false;

                DoorInteractable interactable = Undo.AddComponent<DoorInteractable>(doorRoot);
                float openingAngle = hingeAtPositiveEdge ? -90f : 90f;
                interactable.Configure(
                    hinge,
                    width,
                    height,
                    openingAngle,
                    GetDisplayName(source.name),
                    widthAlongX);

                Rigidbody body = doorRoot.GetComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;

                // Hide the original leaf only after its interactive visual copy
                // and collision setup have both been created successfully.
                Undo.RecordObject(source.gameObject, "Hide Original Static Door Visual");
                source.gameObject.SetActive(false);
                EditorUtility.SetDirty(source.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(source.gameObject);

                EditorUtility.SetDirty(doorRoot);
                EditorUtility.SetDirty(interactable);
                existingDoorNames.Add(interactiveName);
                added++;
            }
            catch (Exception exception)
            {
                if (doorRoot != null)
                    Undo.DestroyObjectImmediate(doorRoot);
                if (visualCopy != null)
                    Undo.DestroyObjectImmediate(visualCopy);

                Debug.LogError("[HouseDoorInteractionSetup] Failed on " + source.name + ": " + exception);
                failed++;
            }
        }

        if (added > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.SetDirty(generatedRoot);
            Selection.activeGameObject = generatedRoot;
        }

        EditorUtility.DisplayDialog(
            "House Door Setup",
            "Interactive building doors created: " + added + "\n" +
            "Already configured / skipped: " + skipped + "\n" +
            "Failed safely: " + failed + "\n\n" +
            (added > 0
                ? "Save the scene with Ctrl+S. In Play Mode, approach a door and press E to open or close it."
                : "No scene changes were made."),
            "OK");

        Debug.Log("[Gardien Furtif] House door setup: added=" + added +
                  ", skipped=" + skipped + ", failed=" + failed);
    }

    [MenuItem("Tools/Gardien Furtif/House/03 - Restore Original House Doors")]
    public static void RestoreOriginalHouseDoors()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        if (buildingRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Restore House Doors",
                "Could not find FOB_LOD in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        Transform doorsContainer = buildingRoot.transform.Find(DoorsContainerName);
        if (doorsContainer == null)
        {
            EditorUtility.DisplayDialog(
                "Restore House Doors",
                "Could not find FOB_LOD/Doors. Nothing was changed.",
                "OK");
            return;
        }

        int restored = 0;
        for (int i = 0; i < doorsContainer.childCount; i++)
        {
            Transform source = doorsContainer.GetChild(i);
            if (source == null || !IsBuildingDoorGroup(source))
                continue;

            if (!source.gameObject.activeSelf)
            {
                Undo.RecordObject(source.gameObject, "Restore Original House Door");
                source.gameObject.SetActive(true);
                EditorUtility.SetDirty(source.gameObject);
                PrefabUtility.RecordPrefabInstancePropertyModifications(source.gameObject);
                restored++;
            }
        }

        GameObject generatedRoot = GameObject.Find(GeneratedRootName);
        bool removedGeneratedCopies = generatedRoot != null;
        if (generatedRoot != null)
            Undo.DestroyObjectImmediate(generatedRoot);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.SetDirty(buildingRoot);
        Selection.activeGameObject = buildingRoot;

        EditorUtility.DisplayDialog(
            "Original House Doors Restored",
            "Original door groups re-enabled: " + restored + "\n" +
            "Generated interactive copies removed: " + (removedGeneratedCopies ? "Yes" : "No") +
            "\n\nThe original imported-model doors and their positions are restored. " +
            "Save the scene with Ctrl+S.",
            "OK");

        Debug.Log("[Gardien Furtif] Restored " + restored +
                  " original house door groups and removed generated interactive copies.");
    }

    private static bool IsBuildingDoorGroup(Transform candidate)
    {
        string lower = candidate.name.ToLowerInvariant();
        if (!lower.Contains("door") ||
            lower.Contains("window") ||
            lower.Contains("handle") ||
            lower.Contains("hinge"))
            return false;

        return !lower.EndsWith("_0", StringComparison.Ordinal) &&
               !lower.EndsWith("_1", StringComparison.Ordinal);
    }

    private static bool TryGetCombinedBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = new Bounds();
        bool hasBounds = false;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || !renderers[i].enabled)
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

        return hasBounds;
    }

    private static string GetDisplayName(string sourceName)
    {
        string value = sourceName.Replace("_LOD", string.Empty)
            .Replace("_", " ")
            .Trim();

        if (value.StartsWith("Door ", StringComparison.Ordinal))
            value = value.Substring("Door ".Length);

        return value;
    }
}
#endif
