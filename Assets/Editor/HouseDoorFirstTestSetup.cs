#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Prepares the original DoorEntry_R_LOD group for a controlled first test.
/// Keeps the original LOD group and meshes in place. No mesh cloning or reparenting.
/// </summary>
public static class HouseDoorFirstTestSetup
{
    [MenuItem("Tools/Gardien Furtif/House/05 - Prepare First Original Door Test")]
    public static void PrepareFirstDoor()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog("First Door Test", "Select DoorEntry_R_LOD or one of its children first.", "OK");
            return;
        }

        Transform doorRoot = selected.transform;
        while (doorRoot.parent != null &&
               (doorRoot.GetComponent<LODGroup>() == null || doorRoot.GetComponent("DoorMech") == null))
        {
            doorRoot = doorRoot.parent;
        }

        if (doorRoot.GetComponent<LODGroup>() == null || doorRoot.GetComponent("DoorMech") == null)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "Could not find a parent with both LOD Group and DoorMech. Select DoorEntry_R_LOD.",
                "OK");
            return;
        }

        if (!doorRoot.name.Equals("DoorEntry_R_LOD", StringComparison.Ordinal))
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "This first test is deliberately limited to DoorEntry_R_LOD. No other door was changed.",
                "OK");
            return;
        }

        Renderer doorRenderer = FindMainDoorRenderer(doorRoot);
        if (doorRenderer == null)
        {
            EditorUtility.DisplayDialog("First Door Test", "Could not find a non-window door renderer. Nothing was changed.", "OK");
            return;
        }

        Bounds localBounds;
        if (!TryGetLocalMeshBounds(doorRoot, doorRenderer, out localBounds))
        {
            EditorUtility.DisplayDialog("First Door Test", "Could not read the selected door mesh bounds. Nothing was changed.", "OK");
            return;
        }

        // DoorEntry_R analysis confirmed that the local mesh begins at X ~= 0,
        // while its width extends in +X. The root origin is therefore the
        // lower-left hinge location authored in the imported asset.
        bool hingeAtMinX = Mathf.Abs(localBounds.min.x) <= 0.06f;
        bool widthAlongX = localBounds.size.x >= localBounds.size.z * 2f;

        if (!widthAlongX || !hingeAtMinX || localBounds.size.x < 0.7f || localBounds.size.y < 1.5f)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "The imported pivot/bounds do not match the verified DoorEntry_R layout. " +
                "Nothing was changed.\n\nBounds: " + localBounds,
                "OK");
            return;
        }

        Component doorMech = doorRoot.GetComponent("DoorMech");
        SerializedObject serializedDoorMech = new SerializedObject(doorMech);
        SerializedProperty openRotation = serializedDoorMech.FindProperty("OpenRotation");
        SerializedProperty closeRotation = serializedDoorMech.FindProperty("CloseRotation");
        SerializedProperty rotationSpeed = serializedDoorMech.FindProperty("rotSpeed");
        SerializedProperty doorBool = serializedDoorMech.FindProperty("doorBool");

        if (openRotation == null || closeRotation == null || rotationSpeed == null || doorBool == null)
        {
            EditorUtility.DisplayDialog(
                "First Door Test",
                "DoorMech fields do not match the script you provided. Nothing was changed.",
                "OK");
            return;
        }

        Undo.RecordObject(doorRoot.gameObject, "Prepare Original Entrance Door");
        Undo.RecordObject(doorMech, "Configure Original DoorMech");

        // The entrance is on the +Z exterior side. +90 degrees around world Y
        // swings the +X leaf toward -Z (inside the building).
        Vector3 closedWorldRotation = doorRoot.eulerAngles;
        Vector3 openWorldRotation = closedWorldRotation + new Vector3(0f, 90f, 0f);

        openRotation.vector3Value = openWorldRotation;
        closeRotation.vector3Value = closedWorldRotation;
        rotationSpeed.floatValue = 2.5f;
        doorBool.boolValue = false;
        serializedDoorMech.ApplyModifiedProperties();

        // DoorMech listens for OnTriggerStay on its own GameObject.
        // A root trigger + kinematic Rigidbody makes that event reliable,
        // while the existing child BoxCollider remains the physical door leaf.
        BoxCollider interactionTrigger = doorRoot.GetComponent<BoxCollider>();
        if (interactionTrigger == null)
            interactionTrigger = Undo.AddComponent<BoxCollider>(doorRoot.gameObject);

        Undo.RecordObject(interactionTrigger, "Configure Door Interaction Trigger");
        interactionTrigger.isTrigger = true;
        interactionTrigger.center = localBounds.center;
        interactionTrigger.size = new Vector3(
            localBounds.size.x + 0.9f,
            localBounds.size.y + 0.25f,
            Mathf.Max(1.8f, localBounds.size.z + 1.6f));
        EditorUtility.SetDirty(interactionTrigger);

        Rigidbody body = doorRoot.GetComponent<Rigidbody>();
        if (body == null)
            body = Undo.AddComponent<Rigidbody>(doorRoot.gameObject);

        Undo.RecordObject(body, "Configure Door Trigger Rigidbody");
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        EditorUtility.SetDirty(body);

        // Preserve the existing solid collider on the leaf mesh.
        Collider[] childColliders = doorRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < childColliders.Length; i++)
        {
            Collider childCollider = childColliders[i];
            if (childCollider == null || childCollider.gameObject == doorRoot.gameObject)
                continue;

            Undo.RecordObject(childCollider, "Keep Original Door Leaf Collider Solid");
            childCollider.isTrigger = false;
            EditorUtility.SetDirty(childCollider);
            PrefabUtility.RecordPrefabInstancePropertyModifications(childCollider);
        }

        // Moving imported geometry must not remain marked as static.
        Transform[] allChildren = doorRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allChildren.Length; i++)
        {
            GameObject item = allChildren[i].gameObject;
            if (item.isStatic)
            {
                Undo.RecordObject(item, "Make Original Door Movable");
                item.isStatic = false;
                EditorUtility.SetDirty(item);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
        }

        EditorUtility.SetDirty(doorRoot.gameObject);
        EditorUtility.SetDirty(doorMech);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorRoot.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorMech);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = doorRoot.gameObject;

        EditorUtility.DisplayDialog(
            "First Original Door Prepared",
            "Prepared only DoorEntry_R_LOD.\n\n" +
            "Open Rotation: " + openWorldRotation + "\n" +
            "Close Rotation: " + closedWorldRotation + "\n" +
            "Rotation Speed: 2.5\n" +
            "Root trigger and kinematic Rigidbody configured.\n" +
            "Original child collider kept solid.\n\n" +
            "Save the scene (Ctrl+S), then test in Play Mode. Press E while standing close to the door.",
            "OK");

        Debug.Log("[Gardien Furtif] Prepared original DoorEntry_R_LOD for first test. " +
                  "No mesh was duplicated or reparented.");
    }

    private static Renderer FindMainDoorRenderer(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        Renderer best = null;
        float bestArea = 0f;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || renderer.name.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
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

            Vector3 world = renderer.transform.TransformPoint(corner);
            Vector3 rootLocal = root.InverseTransformPoint(world);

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
