#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Configures every direct architectural door group under FOB_LOD/Doors.
/// It keeps the original imported meshes and authored edge pivots in place.
/// Ambiguous pivots are skipped safely rather than guessed.
/// </summary>
public static class HouseAllBuildingDoorsSetup
{
    private const string BuildingRootName = "FOB_LOD";
    private const string DoorsContainerName = "Doors";
    private const string ZonePrefix = "InteractionZone_";

    private sealed class DoorPlan
    {
        public Transform Root;
        public Renderer MainRenderer;
        public Bounds LocalBounds;
        public bool WidthAlongX;
        public bool HingeAtMinEdge;
        public float OpeningAngle;
        public Vector3 LocalDoorNormal;
        public string ZoneName;
    }

    [MenuItem("Tools/Gardien Furtif/House/06 - Make All Building Doors Interactive")]
    public static void MakeAllBuildingDoorsInteractive()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        Transform doorsContainer = buildingRoot != null
            ? buildingRoot.transform.Find(DoorsContainerName)
            : null;

        if (doorsContainer == null)
        {
            EditorUtility.DisplayDialog(
                "House Doors",
                "Could not find FOB_LOD/Doors in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        var plans = new List<DoorPlan>();
        var skipped = new List<string>();

        // Build and validate every plan before modifying the scene.
        for (int i = 0; i < doorsContainer.childCount; i++)
        {
            Transform candidate = doorsContainer.GetChild(i);
            if (candidate == null || !IsArchitecturalDoorGroup(candidate))
                continue;

            DoorPlan plan;
            string reason;
            if (TryBuildPlan(candidate, buildingRoot.transform.position, out plan, out reason))
                plans.Add(plan);
            else
                skipped.Add(candidate.name + ": " + reason);
        }

        if (plans.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "House Doors",
                "No door passed the pivot and mesh validation. Nothing was changed.\n\n" +
                string.Join("\n", skipped.ToArray()),
                "OK");
            return;
        }

        int configured = 0;
        var failures = new List<string>();

        for (int i = 0; i < plans.Count; i++)
        {
            DoorPlan plan = plans[i];
            try
            {
                ConfigureDoor(plan);
                configured++;
            }
            catch (Exception exception)
            {
                failures.Add(plan.Root.name + ": " + exception.Message);
                Debug.LogError("[House Doors] Failed to configure " + plan.Root.name + ": " + exception);
            }
        }

        if (configured > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.SetDirty(buildingRoot);
            Selection.activeGameObject = buildingRoot;
        }

        var report = new StringBuilder();
        report.AppendLine("Interactive building doors configured: " + configured + " / " + plans.Count);
        report.AppendLine("Skipped safely: " + skipped.Count);
        report.AppendLine("Setup failures: " + failures.Count);
        report.AppendLine();
        report.AppendLine("Configured doors:");
        for (int i = 0; i < plans.Count; i++)
            report.AppendLine("- " + plans[i].Root.name + " (open " +
                              plans[i].OpeningAngle.ToString("F0") + " degrees)");

        if (skipped.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Skipped:");
            for (int i = 0; i < skipped.Count; i++)
                report.AppendLine("- " + skipped[i]);
        }

        if (failures.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Failures:");
            for (int i = 0; i < failures.Count; i++)
                report.AppendLine("- " + failures[i]);
        }

        string reportText = report.ToString();
        EditorGUIUtility.systemCopyBuffer = reportText;
        Debug.Log("[Gardien Furtif] House door batch setup report:\n" + reportText);

        EditorUtility.DisplayDialog(
            "House Door Setup",
            "Configured: " + configured + " building doors.\n" +
            "Skipped safely: " + skipped.Count + ".\n" +
            "Failures: " + failures.Count + ".\n\n" +
            (configured > 0
                ? "Save the scene with Ctrl+S. Test each floor in Play Mode. Press E near a door."
                : "No scene changes were completed.") +
            "\n\nThe detailed report was copied to the clipboard and written to Console.",
            "OK");
    }

    private static bool IsArchitecturalDoorGroup(Transform candidate)
    {
        if (candidate == null)
            return false;

        string lower = candidate.name.ToLowerInvariant();
        if (!lower.Contains("door") ||
            lower.Contains("window") ||
            lower.Contains("glass") ||
            lower.Contains("handle") ||
            lower.Contains("hinge") ||
            lower.Contains("frame"))
            return false;

        // Some imported upper-floor / roof doors are plain MeshRenderer groups
        // rather than LODGroup roots. Include them; validate their pivot and size below.
        return true;
    }

    [MenuItem("Tools/Gardien Furtif/House/07 - Add Missing Building Doors Only")]
    public static void AddMissingBuildingDoorsOnly()
    {
        GameObject buildingRoot = GameObject.Find(BuildingRootName);
        Transform doorsContainer = buildingRoot != null
            ? buildingRoot.transform.Find(DoorsContainerName)
            : null;

        if (doorsContainer == null)
        {
            EditorUtility.DisplayDialog(
                "Missing House Doors",
                "Could not find FOB_LOD/Doors in the active scene. Nothing was changed.",
                "OK");
            return;
        }

        var missingPlans = new List<DoorPlan>();
        var skipped = new List<string>();

        // Only add doors that do not already have a working generated interaction zone.
        // Existing configured doors, angles, colliders and animations remain untouched.
        for (int i = 0; i < doorsContainer.childCount; i++)
        {
            Transform candidate = doorsContainer.GetChild(i);
            if (!IsArchitecturalDoorGroup(candidate))
                continue;

            string zoneName = ZonePrefix + SanitizeName(candidate.name);
            GameObject existingZone = GameObject.Find(zoneName);
            if (existingZone != null &&
                existingZone.GetComponent<HouseDoorInteraction>() != null)
                continue;

            DoorPlan plan;
            string reason;
            if (TryBuildPlan(candidate, buildingRoot.transform.position, out plan, out reason))
                missingPlans.Add(plan);
            else
                skipped.Add(candidate.name + ": " + reason);
        }

        int configured = 0;
        var failures = new List<string>();

        for (int i = 0; i < missingPlans.Count; i++)
        {
            try
            {
                ConfigureDoor(missingPlans[i]);
                configured++;
            }
            catch (Exception exception)
            {
                failures.Add(missingPlans[i].Root.name + ": " + exception.Message);
                Debug.LogError(
                    "[House Doors] Missing-door setup failed on " +
                    missingPlans[i].Root.name + ": " + exception);
            }
        }

        if (configured > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.SetDirty(buildingRoot);
        }

        var report = new StringBuilder();
        report.AppendLine("Missing building doors added: " + configured);
        report.AppendLine("Skipped safely: " + skipped.Count);
        report.AppendLine("Setup failures: " + failures.Count);

        if (configured > 0)
        {
            report.AppendLine();
            report.AppendLine("Added:");
            for (int i = 0; i < missingPlans.Count; i++)
                report.AppendLine("- " + missingPlans[i].Root.name);
        }

        if (skipped.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Skipped:");
            for (int i = 0; i < skipped.Count; i++)
                report.AppendLine("- " + skipped[i]);
        }

        if (failures.Count > 0)
        {
            report.AppendLine();
            report.AppendLine("Failures:");
            for (int i = 0; i < failures.Count; i++)
                report.AppendLine("- " + failures[i]);
        }

        string reportText = report.ToString();
        EditorGUIUtility.systemCopyBuffer = reportText;
        Debug.Log("[Gardien Furtif] Missing house doors report:\n" + reportText);

        EditorUtility.DisplayDialog(
            "Missing House Doors",
            "Newly configured: " + configured + "\n" +
            "Skipped safely: " + skipped.Count + "\n" +
            "Failures: " + failures.Count + "\n\n" +
            (configured > 0
                ? "Only missing door zones were added. Existing doors were not rebuilt. Save with Ctrl+S."
                : "No additional door was changed. The report was copied to the clipboard and Console."),
            "OK");
    }

    private static bool TryBuildPlan(
        Transform doorRoot,
        Vector3 buildingCenter,
        out DoorPlan plan,
        out string reason)
    {
        plan = null;
        reason = string.Empty;

        LODGroup lodGroup = doorRoot.GetComponent<LODGroup>();
        Renderer mainRenderer = FindMainDoorRenderer(doorRoot, lodGroup);
        if (mainRenderer == null)
        {
            reason = "could not identify the main non-window LOD0 mesh";
            return false;
        }

        Bounds bounds;
        if (!TryGetLocalMeshBounds(doorRoot, mainRenderer, out bounds))
        {
            reason = "mesh bounds unavailable";
            return false;
        }

        if (bounds.size.y < 1.5f || bounds.size.y > 4.5f)
        {
            reason = "mesh height outside expected building-door range (" + bounds.size.y.ToString("F2") + " m)";
            return false;
        }

        bool widthAlongX = bounds.size.x >= bounds.size.z;
        float width = widthAlongX ? bounds.size.x : bounds.size.z;
        if (width < 0.65f || width > 3.0f)
        {
            reason = "door width outside expected range (" + width.ToString("F2") + " m)";
            return false;
        }

        float minEdge = widthAlongX ? bounds.min.x : bounds.min.z;
        float maxEdge = widthAlongX ? bounds.max.x : bounds.max.z;
        float minDistance = Mathf.Abs(minEdge);
        float maxDistance = Mathf.Abs(maxEdge);

        if (minDistance > 0.14f && maxDistance > 0.14f)
        {
            reason = "authored pivot is not on either horizontal mesh edge (min=" +
                     minEdge.ToString("F3") + ", max=" + maxEdge.ToString("F3") + ")";
            return false;
        }

        bool hingeAtMinEdge = minDistance <= maxDistance;
        Vector3 hingeLocal = bounds.center;
        Vector3 freeEdgeLocal = bounds.center;
        if (widthAlongX)
        {
            hingeLocal.x = hingeAtMinEdge ? bounds.min.x : bounds.max.x;
            freeEdgeLocal.x = hingeAtMinEdge ? bounds.max.x : bounds.min.x;
        }
        else
        {
            hingeLocal.z = hingeAtMinEdge ? bounds.min.z : bounds.max.z;
            freeEdgeLocal.z = hingeAtMinEdge ? bounds.max.z : bounds.min.z;
        }

        Vector3 localDoorNormal = widthAlongX ? Vector3.forward : Vector3.right;
        Vector3 hingeWorld = doorRoot.TransformPoint(hingeLocal);
        Vector3 freeEdgeWorld = doorRoot.TransformPoint(freeEdgeLocal);
        Vector3 freeOffsetWorld = freeEdgeWorld - hingeWorld;
        Vector3 doorNormalWorld = doorRoot.TransformDirection(localDoorNormal).normalized;

        // For a player approaching from the positive-normal side, the leaf must
        // swing toward the negative-normal side (push away, never pull toward the player).
        // The runtime mirrors this angle for an approach from the opposite face.
        float turnDirection = Vector3.Dot(
            Vector3.Cross(Vector3.up, freeOffsetWorld),
            doorNormalWorld);
        float openingAngle = turnDirection >= 0f ? -90f : 90f;

        plan = new DoorPlan
        {
            Root = doorRoot,
            MainRenderer = mainRenderer,
            LocalBounds = bounds,
            WidthAlongX = widthAlongX,
            HingeAtMinEdge = hingeAtMinEdge,
            OpeningAngle = openingAngle,
            LocalDoorNormal = localDoorNormal,
            ZoneName = ZonePrefix + SanitizeName(doorRoot.name)
        };

        return true;
    }

    private static Renderer FindMainDoorRenderer(Transform root, LODGroup lodGroup)
    {
        // Prefer LOD0 when it contains a usable leaf mesh.
        LOD[] levels = lodGroup != null ? lodGroup.GetLODs() : Array.Empty<LOD>();
        if (levels.Length > 0)
        {
            Renderer bestLod0 = FindBestDoorRenderer(root, levels[0].renderers);
            if (bestLod0 != null)
                return bestLod0;
        }

        // Roof / imported doors can have an empty LOD0, no LODGroup, or a
        // SkinnedMeshRenderer instead of a MeshFilter. Fall back to all descendants.
        return FindBestDoorRenderer(root, root.GetComponentsInChildren<Renderer>(true));
    }

    private static Renderer FindBestDoorRenderer(Transform root, Renderer[] candidates)
    {
        if (candidates == null || candidates.Length == 0)
            return null;

        Renderer best = null;
        float bestScore = 0f;

        for (int i = 0; i < candidates.Length; i++)
        {
            Renderer renderer = candidates[i];
            if (renderer == null)
                continue;

            string name = renderer.name.ToLowerInvariant();
            if (name.Contains("window") || name.Contains("glass") ||
                name.Contains("handle") || name.Contains("hinge") ||
                name.Contains("frame"))
                continue;

            Bounds localBounds;
            if (!TryGetLocalMeshBounds(root, renderer, out localBounds))
                continue;

            float height = localBounds.size.y;
            float width = Mathf.Max(localBounds.size.x, localBounds.size.z);
            if (height < 1.2f || height > 5.0f || width < 0.5f || width > 3.5f)
                continue;

            // Favor the large, tall door leaf rather than small fittings or trim.
            float area = height * width;
            float thickness = Mathf.Max(0.01f, Mathf.Min(localBounds.size.x, localBounds.size.z));
            float verticalLeafScore = area / Mathf.Sqrt(thickness);
            if (verticalLeafScore > bestScore)
            {
                bestScore = verticalLeafScore;
                best = renderer;
            }
        }

        return best;
    }

    private static bool TryGetLocalMeshBounds(Transform root, Renderer renderer, out Bounds result)
    {
        result = new Bounds();
        if (root == null || renderer == null)
            return false;

        Bounds sourceBounds;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;

        if (filter != null && filter.sharedMesh != null)
        {
            sourceBounds = filter.sharedMesh.bounds;
        }
        else if (skinned != null && skinned.sharedMesh != null)
        {
            sourceBounds = skinned.localBounds;
            if (sourceBounds.size.sqrMagnitude < 0.0001f)
                sourceBounds = skinned.sharedMesh.bounds;
        }
        else
        {
            // Renderer.localBounds supports imported renderer types that do not expose
            // a MeshFilter directly. Fall back to world bounds only if local bounds are empty.
            sourceBounds = renderer.localBounds;
            if (sourceBounds.size.sqrMagnitude < 0.0001f)
                return TryGetWorldBoundsInRootSpace(root, renderer, out result);
        }

        Vector3 min = sourceBounds.min;
        Vector3 max = sourceBounds.max;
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

        return hasPoint && result.size.sqrMagnitude > 0.0001f;
    }

    private static bool TryGetWorldBoundsInRootSpace(Transform root, Renderer renderer, out Bounds result)
    {
        result = new Bounds();
        Bounds worldBounds = renderer.bounds;
        Vector3 min = worldBounds.min;
        Vector3 max = worldBounds.max;
        bool hasPoint = false;

        for (int x = 0; x < 2; x++)
        for (int y = 0; y < 2; y++)
        for (int z = 0; z < 2; z++)
        {
            Vector3 corner = new Vector3(
                x == 0 ? min.x : max.x,
                y == 0 ? min.y : max.y,
                z == 0 ? min.z : max.z);
            Vector3 rootLocal = root.InverseTransformPoint(corner);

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

        return hasPoint && result.size.sqrMagnitude > 0.0001f;
    }

    private static void ConfigureDoor(DoorPlan plan)
    {
        Transform doorRoot = plan.Root;

        // Remove/recreate only this tool's stationary zone; rerunning the menu
        // updates settings without accumulating duplicate interaction triggers.
        GameObject previousZone = GameObject.Find(plan.ZoneName);
        if (previousZone != null)
        {
            if (previousZone.GetComponent<HouseDoorInteraction>() == null)
                throw new InvalidOperationException(
                    "An unrelated object already uses the generated zone name " + plan.ZoneName);
            Undo.DestroyObjectImmediate(previousZone);
        }

        Undo.RecordObject(doorRoot.gameObject, "Configure Original Building Door");

        // Disable every legacy DoorMech inside the imported group so there is
        // only one system controlling its rotation.
        MonoBehaviour[] behaviours = doorRoot.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];
            if (behaviour == null ||
                !behaviour.GetType().Name.Equals("DoorMech", StringComparison.Ordinal))
                continue;

            Undo.RecordObject(behaviour, "Disable Legacy DoorMech");
            behaviour.enabled = false;
            EditorUtility.SetDirty(behaviour);
            PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
        }

        // Imported geometry moves at runtime, so remove Static flags from the
        // whole door group, but leave the rest of FOB_LOD untouched.
        Transform[] hierarchy = doorRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hierarchy.Length; i++)
        {
            GameObject item = hierarchy[i].gameObject;
            if (!item.isStatic)
                continue;

            Undo.RecordObject(item, "Make Building Door Movable");
            item.isStatic = false;
            EditorUtility.SetDirty(item);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
        }

        // Keep exactly one physical leaf collider, on the selected LOD0 door
        // mesh. Windows and lower-detail LOD renderers do not block movement.
        Collider[] colliders = doorRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider collider = colliders[i];
            if (collider == null)
                continue;

            bool isMainLeafCollider = collider.gameObject == plan.MainRenderer.gameObject;
            Undo.RecordObject(collider, "Configure Building Door Collider");
            collider.enabled = isMainLeafCollider;
            collider.isTrigger = false;
            EditorUtility.SetDirty(collider);
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        }

        Collider mainCollider = plan.MainRenderer.GetComponent<Collider>();
        if (mainCollider == null)
        {
            // Use the original door root's local bounds so this also works for
            // SkinnedMeshRenderer / imported renderers without a MeshFilter.
            BoxCollider box = doorRoot.GetComponent<BoxCollider>();
            if (box == null)
                box = Undo.AddComponent<BoxCollider>(doorRoot.gameObject);

            Undo.RecordObject(box, "Create Main Building Door Collider");
            box.center = plan.LocalBounds.center;
            box.size = plan.LocalBounds.size;
            box.isTrigger = false;
            box.enabled = true;
            EditorUtility.SetDirty(box);
            PrefabUtility.RecordPrefabInstancePropertyModifications(box);
        }
        else
        {
            Undo.RecordObject(mainCollider, "Enable Main Building Door Collider");
            mainCollider.enabled = true;
            mainCollider.isTrigger = false;
        }

        Rigidbody doorBody = doorRoot.GetComponent<Rigidbody>();
        if (doorBody == null)
            doorBody = Undo.AddComponent<Rigidbody>(doorRoot.gameObject);

        Undo.RecordObject(doorBody, "Configure Building Door Rigidbody");
        doorBody.isKinematic = true;
        doorBody.useGravity = false;
        doorBody.interpolation = RigidbodyInterpolation.Interpolate;
        doorBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        doorBody.detectCollisions = true;
        EditorUtility.SetDirty(doorBody);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorBody);

        // Separate interaction zone remains fixed while the door leaf rotates.
        GameObject zone = new GameObject(plan.ZoneName);
        Undo.RegisterCreatedObjectUndo(zone, "Create Building Door Interaction Zone");
        zone.transform.SetPositionAndRotation(
            doorRoot.TransformPoint(plan.LocalBounds.center),
            doorRoot.rotation);
        zone.transform.localScale = Vector3.one;

        BoxCollider trigger = Undo.AddComponent<BoxCollider>(zone);
        trigger.isTrigger = true;
        trigger.center = Vector3.zero;

        float sideDepth = Mathf.Max(
            1.8f,
            (plan.WidthAlongX ? plan.LocalBounds.size.z : plan.LocalBounds.size.x) + 1.6f);

        trigger.size = plan.WidthAlongX
            ? new Vector3(plan.LocalBounds.size.x + 1.0f, plan.LocalBounds.size.y + 0.25f, sideDepth)
            : new Vector3(sideDepth, plan.LocalBounds.size.y + 0.25f, plan.LocalBounds.size.z + 1.0f);

        Rigidbody triggerBody = Undo.AddComponent<Rigidbody>(zone);
        triggerBody.isKinematic = true;
        triggerBody.useGravity = false;
        triggerBody.interpolation = RigidbodyInterpolation.Interpolate;

        HouseDoorInteraction interaction = Undo.AddComponent<HouseDoorInteraction>(zone);
        interaction.Configure(doorRoot, doorBody, plan.OpeningAngle, 180f, plan.LocalDoorNormal);

        EditorUtility.SetDirty(interaction);
        EditorUtility.SetDirty(zone);
        EditorUtility.SetDirty(doorRoot.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(interaction);
        PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
        PrefabUtility.RecordPrefabInstancePropertyModifications(doorRoot.gameObject);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return (a - b).sqrMagnitude;
    }

    private static string SanitizeName(string value)
    {
        return value.Replace(" ", "_")
            .Replace("(", string.Empty)
            .Replace(")", string.Empty)
            .Replace("/", "_")
            .Replace("\\", "_");
    }
}
#endif
