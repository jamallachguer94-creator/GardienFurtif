#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Prepares only the first verified original door.
/// Keeps the imported mesh hierarchy and authored pivot in place.
/// A separate stationary trigger controls the rotating door rigidbody.
/// </summary>
public static class HouseDoorFirstTestSetup
{
    private const string BuildingRootName = "FOB_LOD";
    private const string DoorsContainerName = "Doors";
    private const string DoorGroupName = "DoorEntry_R_LOD";
    private const string InteractionZoneName = "InteractionZone_DoorEntry_R_LOD";

    [MenuItem("Tools/Gardien Furtif/House/05 - Prepare First Original Door Test")]
    public static void PrepareFirstDoor()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        Transform doorsContainer = buildingRoot != null
            ? buildingRoot.transform.Find(DoorsContainerName)
            : null;
        Transform doorRoot = doorsContainer != null
            ? doorsContainer.Find(DoorGroupName)
            : null;

        if (doorRoot == null)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "Could not find FOB_LOD/Doors/DoorEntry_R_LOD in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        Renderer mainDoorRenderer = FindMainDoorRenderer(doorRoot);
        Bounds localBounds;
        if (mainDoorRenderer == null || !TryGetLocalMeshBounds(doorRoot, mainDoorRenderer, out localBounds))
        {
            EditorUtility.DisplayDialog("First Door Test", "Could not read the main door mesh. Nothing was changed.", "OK");
            return;
        }

        // Verified from the supplied Unity report:
        // main door mesh bounds begin at local X ~= 0 and extend toward +X.
        // The imported group origin is already at the lower-left hinge edge.
        bool widthAlongX = localBounds.size.x >= localBounds.size.z * 2f;
        bool hingeAtMinX = Mathf.Abs(localBounds.min.x) <= 0.06f;
        if (!widthAlongX || !hingeAtMinX ||
            localBounds.size.x < 0.7f || localBounds.size.y < 1.5f)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "Door pivot validation failed. Nothing was changed.\n\nBounds: " + localBounds,
                "OK");
            return;
        }

        // Verify the old script is present before making any changes.
        Component oldDoorMech = doorRoot.GetComponent("DoorMech");
        if (oldDoorMech == null)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "DoorMech was not found on DoorEntry_R_LOD. Nothing was changed.",
                "OK");
            return;
        }

        HouseDoorInteraction runtimeScript = null;
        GameObject oldZone = GameObject.Find(InteractionZoneName);
        if (oldZone != null)
        {
            runtimeScript = oldZone.GetComponent<HouseDoorInteraction>();
            if (runtimeScript == null)
            {
                EditorUtility.DisplayDialog(
                    "First Door Test",
                    "An object named " + InteractionZoneName +
                    " already exists but does not contain HouseDoorInteraction. Rename or inspect it first. Nothing was changed.",
                    "OK");
                return;
            }

            Undo.DestroyObjectImmediate(oldZone);
        }

        Undo.RecordObject(doorRoot.gameObject, "Prepare Original Entrance Door");
        if (oldDoorMech is Behaviour oldBehaviour)
        {
            Undo.RecordObject(oldBehaviour, "Disable Legacy DoorMech");
            oldBehaviour.enabled = false;
            EditorUtility.SetDirty(oldBehaviour);
            PrefabUtility.RecordPrefabInstancePropertyModifications(oldBehaviour);
        }

        // Moving geometry cannot remain marked static.
        Transform[] doorChildren = doorRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < doorChildren.Length; i++)
        {
            GameObject item = doorChildren[i].gameObject;
            if (item.isStatic)
            {
                Undo.RecordObject(item, "Make Original Door Movable");
                item.isStatic = false;
                EditorUtility.SetDirty(item);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }

        // Keep the imported solid collider on the door leaf.
        Collider[] existingColliders = doorRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < existingColliders.Length; i++)
        {
            Collider collider = existingColliders[i];
            if (collider == null)
                continue;

            Undo.RecordObject(collider, "Keep Original Door Collider Solid");
            collider.isTrigger = false;
            EditorUtility.SetDirty(collider);
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        }

        Rigidbody doorBody = doorRoot.GetComponent<Rigidbody>();
        if (doorBody == null)
            doorBody = Undo.AddComponent<Rigidbody>(doorRoot.gameObject);

        Undo.RecordObject(doorBody, "Configure Original Door Rigidbody");
        doorBody.isKinematic = true;
        doorBody.useGravity = false;
        doorBody.interpolation = RigidbodyInterpolation.Interpolate;
        doorBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        EditorUtility.SetDirty(doorBody);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorBody);

        // This trigger is a separate scene object. It does not rotate with the door.
        GameObject interactionZone = new GameObject(InteractionZoneName);
        Undo.RegisterCreatedObjectUndo(interactionZone, "Create Stationary Door Interaction Zone");
        Vector3 worldCenter = doorRoot.TransformPoint(localBounds.center);
        interactionZone.transform.SetPositionAndRotation(worldCenter, doorRoot.rotation);
        interactionZone.transform.localScale = Vector3.one;

        BoxCollider trigger = Undo.AddComponent<BoxCollider>(interactionZone);
        trigger.isTrigger = true;
        trigger.center = Vector3.zero;
        trigger.size = new Vector3(
            localBounds.size.x + 0.9f,
            localBounds.size.y + 0.25f,
            Mathf.Max(1.8f, localBounds.size.z + 1.6f));

        Rigidbody triggerBody = Undo.AddComponent<Rigidbody>(interactionZone);
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;
        triggerBody.interpolation = RigidbodyInterpolation.Interpolate;

        HouseDoorInteraction interaction = Undo.AddComponent<HouseDoorInteraction>(interactionZone);
        // First test angle: +90 degrees around Y swings this +X-extending leaf toward world -Z.
        // Verify the swing direction in Play Mode before applying any setup to other doors.
        interaction.Configure(doorRoot, doorBody, 90f, 180f, Vector3.forward);

        EditorUtility.SetDirty(interaction);
        EditorUtility.SetDirty(interactionZone);
        EditorUtility.SetDirty(doorRoot.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorRoot.gameObject);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Selection.activeGameObject = doorRoot.gameObject;

        EditorUtility.DisplayDialog(
            "First Original Door Prepared",
            "Prepared only DoorEntry_R_LOD.\n\n" +
            "Original pivot preserved. No mesh was copied or reparented.\n" +
            "Old DoorMech disabled to prevent competing rotation.\n" +
            "Original solid leaf collider preserved.\n" +
            "A separate fixed E-key trigger was created.\n\n" +
            "Save the scene with Ctrl+S, then test in Play Mode. Press E near the door.",
            "OK");

        Debug.Log("[Gardien Furtif] Prepared only the original DoorEntry_R_LOD with a stationary interaction zone.");
    }

    private static Renderer FindMainDoorRenderer(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Renderer best = null;
        float bestArea = 0f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null ||
                renderer.name.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;

            Bounds bounds = filter.sharedMesh.bounds;
            float area = bounds.size.x * bounds.size.y;
            if (area > bestArea)
            {
                bestArea = area;
                best = renderer;
            }
        }

        return best;
    }

    private static bool TryGetLocalMeshBounds(Transform root, Renderer renderer, out Bounds result)
    {
        result = new Bounds();
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
            return false;

        Bounds meshBounds = filter.sharedMesh.bounds;
        Vector3 min = meshBounds.min;
        Vector3 max = meshBounds.max;
        bool hasPoint = false;

        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 2; y++)
        for (int z = 0; z < 2; z++)
        {
            Vector3 corner = new Vector3(
                x == 0 ? min.x : max.x,
                y == 0 ? min.y : max.y,
                z == 0 ? min.z : max.z);

            Vector3 rootLocal = root.InverseTransformPoint(renderer.transform.TransformPoint(corner));
            if (!hasPoint)
            {
                result = new Bounds(rootLocal, Vector3.zero);
                hasPoint = true;
            }
            else
            {
                result.Encapsulate(rootLocal);
            }
        }

        return hasPoint;
    }
}
#endif
