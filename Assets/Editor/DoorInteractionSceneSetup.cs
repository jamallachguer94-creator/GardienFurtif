#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds movable door leaves and interaction triggers to an already generated office.
/// This is intentionally non-destructive: existing architecture, furniture, lights and cameras stay in place.
/// </summary>
public static class DoorInteractionSceneSetup
{
    private const string OfficeRootName = "OfficeEnvironment_Generated";
    private const string DoorRootName = "DoorInteractable";

    [MenuItem("Tools/Gardien Furtif/Doors/01 - Add Interaction To Existing Office Doors")]
    public static void AddInteractionToExistingDoors()
    {
        GameObject officeRoot = GameObject.Find(OfficeRootName);
        if (officeRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Door Setup",
                "Could not find '" + OfficeRootName + "' in the active scene. Open the generated office scene first. Nothing was changed.",
                "OK");
            return;
        }

        Transform architecture = officeRoot.transform.Find("Architecture");
        if (architecture == null)
            architecture = officeRoot.transform;

        Transform[] all = architecture.GetComponentsInChildren<Transform>(true);
        var existingDoors = new List<DoorInteractable>(
            officeRoot.GetComponentsInChildren<DoorInteractable>(true));

        int added = 0;
        int skipped = 0;

        // Horizontal openings: the two frame posts are separated along world X.
        foreach (Transform leftPost in all)
        {
            if (leftPost == null || !leftPost.name.EndsWith(" Left Post"))
                continue;

            string prefix = leftPost.name.Substring(0, leftPost.name.Length - " Left Post".Length);
            Transform rightPost = leftPost.parent != null
                ? leftPost.parent.Find(prefix + " Right Post")
                : null;

            if (rightPost == null)
                continue;

            Vector3 center = (leftPost.position + rightPost.position) * 0.5f;
            float width = Vector3.Distance(leftPost.position, rightPost.position);
            float height = Mathf.Min(2.25f, Mathf.Min(leftPost.lossyScale.y, rightPost.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            Material material = GetSharedMaterial(leftPost);
            DoorInteractable door = CreateDoor(
                leftPost.parent,
                prefix.Replace(" Door Frame", string.Empty),
                center,
                width,
                height,
                true,
                -90f,
                material);

            if (door != null)
            {
                existingDoors.Add(door);
                added++;
            }
        }

        // Vertical openings: the two frame posts are separated along world Z.
        foreach (Transform lowerPost in all)
        {
            if (lowerPost == null || !lowerPost.name.EndsWith(" Lower Post"))
                continue;

            string prefix = lowerPost.name.Substring(0, lowerPost.name.Length - " Lower Post".Length);
            Transform upperPost = lowerPost.parent != null
                ? lowerPost.parent.Find(prefix + " Upper Post")
                : null;

            if (upperPost == null)
                continue;

            Vector3 center = (lowerPost.position + upperPost.position) * 0.5f;
            float width = Vector3.Distance(lowerPost.position, upperPost.position);
            float height = Mathf.Min(2.25f, Mathf.Min(lowerPost.lossyScale.y, upperPost.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            Material material = GetSharedMaterial(lowerPost);
            DoorInteractable door = CreateDoor(
                lowerPost.parent,
                prefix.Replace(" Door Frame", string.Empty),
                center,
                width,
                height,
                false,
                90f,
                material);

            if (door != null)
            {
                existingDoors.Add(door);
                added++;
            }
        }

        if (added == 0)
        {
            EditorUtility.DisplayDialog(
                "Door Setup",
                "No new door leaves were added. Existing doors were left untouched.\n\n" +
                "Found and skipped already configured doors: " + skipped + ".",
                "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.SetDirty(officeRoot);
        Selection.activeGameObject = officeRoot;

        EditorUtility.DisplayDialog(
            "Door Setup Complete",
            "Added " + added + " interactive hinged door(s).\n" +
            "Skipped existing configured doors: " + skipped + ".\n\n" +
            "Save the scene with Ctrl+S. In Play Mode, approach a door and press E to open or close it.",
            "OK");

        Debug.Log("[Gardien Furtif] Added " + added + " interactive office doors.");
    }

    private static bool HasDoorNear(List<DoorInteractable> doors, Vector3 position)
    {
        for (int i = 0; i < doors.Count; i++)
        {
            if (doors[i] != null && Vector3.Distance(doors[i].transform.position, position) < 0.25f)
                return true;
        }

        return false;
    }

    private static Material GetSharedMaterial(Transform framePost)
    {
        Renderer renderer = framePost.GetComponent<Renderer>();
        return renderer != null ? renderer.sharedMaterial : null;
    }

    private static DoorInteractable CreateDoor(
        Transform parent,
        string displayName,
        Vector3 center,
        float width,
        float height,
        bool horizontalOpening,
        float openingAngle,
        Material material)
    {
        if (parent == null || width < 0.7f || height < 1.2f)
            return null;

        GameObject doorRoot = new GameObject(displayName + "_" + DoorRootName);
        Undo.RegisterCreatedObjectUndo(doorRoot, "Add Interactive Door");
        doorRoot.transform.SetParent(parent, true);
        doorRoot.transform.SetPositionAndRotation(center, Quaternion.identity);
        doorRoot.transform.localScale = Vector3.one;

        DoorInteractable interactable = Undo.AddComponent<DoorInteractable>(doorRoot);

        GameObject hingeObject = new GameObject("Hinge");
        Undo.RegisterCreatedObjectUndo(hingeObject, "Create Door Hinge");
        Transform hinge = hingeObject.transform;
        hinge.SetParent(doorRoot.transform, false);

        GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(leaf, "Create Door Leaf");
        leaf.name = "Door Leaf";
        leaf.transform.SetParent(hinge, false);

        const float edgeInset = 0.06f;
        if (horizontalOpening)
        {
            hinge.localPosition = new Vector3(-width * 0.5f + edgeInset, 0f, 0f);
            leaf.transform.localPosition = new Vector3(width * 0.5f - edgeInset, height * 0.5f, 0f);
            leaf.transform.localScale = new Vector3(width - edgeInset * 2f, height, 0.08f);
        }
        else
        {
            hinge.localPosition = new Vector3(0f, 0f, -width * 0.5f + edgeInset);
            leaf.transform.localPosition = new Vector3(0f, height * 0.5f, width * 0.5f - edgeInset);
            leaf.transform.localScale = new Vector3(0.08f, height, width - edgeInset * 2f);
        }

        Renderer leafRenderer = leaf.GetComponent<Renderer>();
        if (leafRenderer != null && material != null)
            leafRenderer.sharedMaterial = material;

        doorRoot.isStatic = false;
        leaf.isStatic = false;

        interactable.Configure(
            hinge,
            width,
            height,
            openingAngle,
            displayName,
            horizontalOpening);

        PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);
        PrefabUtility.RecordPrefabInstancePropertyModifications(leaf.transform);
        return interactable;
    }
}
#endif
