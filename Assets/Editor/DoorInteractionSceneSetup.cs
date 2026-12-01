#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds hinged, player-operated leaves to existing generated office door frames.
/// Safe to run more than once: existing interactive doors are detected and preserved.
/// </summary>
public static class DoorInteractionSceneSetup
{
    private const string OfficeRootName = "OfficeEnvironment_Generated";
    private const string OfficeHeistRootName = "OfficeHeist_Generated";

    [MenuItem("Tools/Gardien Furtif/Doors/01 - Add Interaction To Existing Office Doors")]
    public static void AddInteractionToExistingDoors()
    {
        GameObject officeRoot = GameObject.Find(OfficeRootName);
        GameObject officeHeistRoot = GameObject.Find(OfficeHeistRootName);

        if (officeRoot == null && officeHeistRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Door Setup",
                "Could not find a generated office root in the active scene. Build the office first. Nothing was changed.",
                "OK");
            return;
        }

        var existingDoors = new List<DoorInteractable>();
        if (officeRoot != null)
            existingDoors.AddRange(officeRoot.GetComponentsInChildren<DoorInteractable>(true));
        if (officeHeistRoot != null)
            existingDoors.AddRange(officeHeistRoot.GetComponentsInChildren<DoorInteractable>(true));

        int added = 0;
        int skipped = 0;

        if (officeRoot != null)
        {
            Transform architecture = officeRoot.transform.Find("Architecture");
            if (architecture == null) architecture = officeRoot.transform;
            AddDoorsFromSimpleOfficeFrames(architecture, existingDoors, ref added, ref skipped);
        }

        if (officeHeistRoot != null)
        {
            Transform architecture = officeHeistRoot.transform.Find("Building_Architecture");
            if (architecture == null) architecture = officeHeistRoot.transform;
            AddDoorsFromLegacyHeistLeaves(architecture, existingDoors, ref added, ref skipped);
        }

        if (added == 0)
        {
            EditorUtility.DisplayDialog(
                "Door Setup",
                "No new doors were added. Existing interactive doors were left untouched.\n\n" +
                "If the office was just generated, check that its normal door frames are present. " +
                "Wide open archways do not receive doors.",
                "OK");
            return;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        if (officeRoot != null) EditorUtility.SetDirty(officeRoot);
        if (officeHeistRoot != null) EditorUtility.SetDirty(officeHeistRoot);

        Selection.activeGameObject = officeHeistRoot != null ? officeHeistRoot : officeRoot;

        EditorUtility.DisplayDialog(
            "Door Setup Complete",
            "Added " + added + " interactive hinged door(s).\n" +
            "Skipped already configured doors: " + skipped + ".\n\n" +
            "Save the scene with Ctrl+S. In Play Mode, approach a door and press E to open or close it.",
            "OK");

        Debug.Log("[Gardien Furtif] Added " + added + " interactive office doors.");
    }

    private static void AddDoorsFromSimpleOfficeFrames(
        Transform architecture,
        List<DoorInteractable> existingDoors,
        ref int added,
        ref int skipped)
    {
        Transform[] all = architecture.GetComponentsInChildren<Transform>(true);

        // Horizontal openings: frame posts are separated along world X.
        foreach (Transform leftPost in all)
        {
            if (leftPost == null || !leftPost.name.EndsWith(" Left Post"))
                continue;

            string prefix = leftPost.name.Substring(0, leftPost.name.Length - " Left Post".Length);
            Transform rightPost = leftPost.parent != null
                ? leftPost.parent.Find(prefix + " Right Post")
                : null;

            if (rightPost == null) continue;

            Vector3 center = (leftPost.position + rightPost.position) * 0.5f;
            center.y -= (leftPost.lossyScale.y + rightPost.lossyScale.y) * 0.25f;
            float width = Vector3.Distance(leftPost.position, rightPost.position);
            float height = Mathf.Min(2.25f, Mathf.Min(leftPost.lossyScale.y, rightPost.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            DoorInteractable door = CreateDoor(
                leftPost.parent,
                GetFriendlyName(prefix),
                center,
                width,
                height,
                true,
                -90f,
                GetSharedMaterial(leftPost));

            if (door != null)
            {
                existingDoors.Add(door);
                added++;
            }
        }

        // Vertical openings: frame posts are separated along world Z.
        foreach (Transform lowerPost in all)
        {
            if (lowerPost == null || !lowerPost.name.EndsWith(" Lower Post"))
                continue;

            string prefix = lowerPost.name.Substring(0, lowerPost.name.Length - " Lower Post".Length);
            Transform upperPost = lowerPost.parent != null
                ? lowerPost.parent.Find(prefix + " Upper Post")
                : null;

            if (upperPost == null) continue;

            Vector3 center = (lowerPost.position + upperPost.position) * 0.5f;
            center.y -= (lowerPost.lossyScale.y + upperPost.lossyScale.y) * 0.25f;
            float width = Vector3.Distance(lowerPost.position, upperPost.position);
            float height = Mathf.Min(2.25f, Mathf.Min(lowerPost.lossyScale.y, upperPost.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            DoorInteractable door = CreateDoor(
                lowerPost.parent,
                GetFriendlyName(prefix),
                center,
                width,
                height,
                false,
                90f,
                GetSharedMaterial(lowerPost));

            if (door != null)
            {
                existingDoors.Add(door);
                added++;
            }
        }
    }

    private static void AddDoorsFromLegacyHeistLeaves(
        Transform architecture,
        List<DoorInteractable> existingDoors,
        ref int added,
        ref int skipped)
    {
        Transform[] all = architecture.GetComponentsInChildren<Transform>(true);

        // The previous two-storey builder represented opened doors with a small static leaf.
        // Re-create a full hinged leaf from its jamb pair and disable only that old leaf.
        foreach (Transform leftJamb in all)
        {
            if (leftJamb == null || !leftJamb.name.EndsWith("_LeftJamb"))
                continue;

            string prefix = leftJamb.name.Substring(0, leftJamb.name.Length - "_LeftJamb".Length);
            Transform rightJamb = leftJamb.parent != null
                ? leftJamb.parent.Find(prefix + "_RightJamb")
                : null;
            Transform legacyLeaf = leftJamb.parent != null
                ? leftJamb.parent.Find(prefix + "_OpenLeaf")
                : null;

            if (rightJamb == null || legacyLeaf == null)
                continue;

            Vector3 center = (leftJamb.position + rightJamb.position) * 0.5f;
            center.y -= (leftJamb.lossyScale.y + rightJamb.lossyScale.y) * 0.25f;
            float width = Vector3.Distance(leftJamb.position, rightJamb.position) + 0.08f;
            float height = Mathf.Min(2.25f, Mathf.Min(leftJamb.lossyScale.y, rightJamb.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            DoorInteractable door = CreateDoor(
                leftJamb.parent,
                GetFriendlyName(prefix),
                center,
                width,
                height,
                true,
                -90f,
                GetSharedMaterial(leftJamb));

            if (door != null)
            {
                Undo.RecordObject(legacyLeaf.gameObject, "Disable Legacy Static Door Leaf");
                legacyLeaf.gameObject.SetActive(false);
                EditorUtility.SetDirty(legacyLeaf.gameObject);
                existingDoors.Add(door);
                added++;
            }
        }

        // Doors in walls running along the Z axis.
        foreach (Transform southJamb in all)
        {
            if (southJamb == null || !southJamb.name.EndsWith("_SouthJamb"))
                continue;

            string prefix = southJamb.name.Substring(0, southJamb.name.Length - "_SouthJamb".Length);
            Transform northJamb = southJamb.parent != null
                ? southJamb.parent.Find(prefix + "_NorthJamb")
                : null;
            Transform legacyLeaf = southJamb.parent != null
                ? southJamb.parent.Find(prefix + "_OpenLeaf")
                : null;

            if (northJamb == null || legacyLeaf == null)
                continue;

            Vector3 center = (southJamb.position + northJamb.position) * 0.5f;
            center.y -= (southJamb.lossyScale.y + northJamb.lossyScale.y) * 0.25f;
            float width = Vector3.Distance(southJamb.position, northJamb.position) + 0.08f;
            float height = Mathf.Min(2.25f, Mathf.Min(southJamb.lossyScale.y, northJamb.lossyScale.y) - 0.08f);

            if (HasDoorNear(existingDoors, center))
            {
                skipped++;
                continue;
            }

            DoorInteractable door = CreateDoor(
                southJamb.parent,
                GetFriendlyName(prefix),
                center,
                width,
                height,
                false,
                90f,
                GetSharedMaterial(southJamb));

            if (door != null)
            {
                Undo.RecordObject(legacyLeaf.gameObject, "Disable Legacy Static Door Leaf");
                legacyLeaf.gameObject.SetActive(false);
                EditorUtility.SetDirty(legacyLeaf.gameObject);
                existingDoors.Add(door);
                added++;
            }
        }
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

    private static string GetFriendlyName(string rawName)
    {
        string name = rawName.Replace(" Door Frame", string.Empty)
            .Replace("_Door_", " ")
            .Replace("_", " ")
            .Trim();
        return string.IsNullOrWhiteSpace(name) ? "Door" : name;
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

        GameObject doorRoot = new GameObject(displayName + "_DoorInteractable");
        Undo.RegisterCreatedObjectUndo(doorRoot, "Add Interactive Door");
        doorRoot.transform.SetParent(parent, true);
        doorRoot.transform.SetPositionAndRotation(center, Quaternion.identity);
        doorRoot.transform.localScale = Vector3.one;

        DoorInteractable interactable = Undo.AddComponent<DoorInteractable>(doorRoot);
        Undo.RecordObject(interactable, "Configure Interactive Door");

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
        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(doorRoot);

        PrefabUtility.RecordPrefabInstancePropertyModifications(interactable);
        PrefabUtility.RecordPrefabInstancePropertyModifications(leaf.transform);
        return interactable;
    }
}
#endif
