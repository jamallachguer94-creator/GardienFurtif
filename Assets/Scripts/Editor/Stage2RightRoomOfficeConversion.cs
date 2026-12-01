#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Converts only FOB_LOD/Props/Stage_2_rightRoom into a secret director office.
/// The old props are deactivated, not destroyed, and can be restored.
/// The house shell, other rooms, doors, windows, player and mission system are untouched.
/// </summary>
public static class Stage2RightRoomOfficeConversion
{
    private const string TargetRoomName = "Stage_2_rightRoom";
    private const string GeneratedName = "Stage_2_rightRoom_SecretOffice_Generated";
    private const string BackupMarkerName = "Stage_2_rightRoom_OriginalFurniture_BackupMarker";
    private const string MaterialFolder = "Assets/Generated/Stage2RightRoomOffice/Materials";

    private static readonly string[][] AssetAliases =
    {
        new[] { "Desk2", "Desk1" },
        new[] { "OfficeChair" },
        new[] { "PC" },
        new[] { "DeskLight" },
        new[] { "DeskPrinter" },
        new[] { "Shelves" },
        new[] { "BigDrawer", "Drawer3", "Drawer2" },
        new[] { "CoffeeTable" },
        new[] { "LoungeChair" },
        new[] { "BookPile4", "BookPile3", "BookPile2", "BookPile1" },
        new[] { "BookOpen" },
        new[] { "PenHolder" },
        new[] { "CoffePot", "CoffeePot", "Mug" },
        new[] { "DeskPlant", "Plant2", "Plant1" },
        new[] { "Clock" }
    };

    [MenuItem("Tools/Gardien Furtif/Environment/Stage 2 Right Room/01 - Preview Secret Office")]
    public static void Preview()
    {
        Transform room = FindTargetRoom();
        if (room == null)
        {
            ShowMissingRoom();
            return;
        }

        List<Transform> kitchenProps = FindKitchenProps(room);
        if (kitchenProps.Count == 0 || !TryMeasureKitchen(room, out Bounds bounds, out float floorY))
        {
            EditorUtility.DisplayDialog("Kitchen Office Preview",
                "No kitchen objects were found in Stage_2_rightRoom. Nothing was changed.", "OK");
            return;
        }

        string[] keyAssets = { "Desk2", "OfficeChair", "PC", "DeskLight", "DeskPrinter", "Shelves", "BigDrawer", "BookPile4" };
        List<string> found = new List<string>();
        List<string> missing = new List<string>();
        foreach (string asset in keyAssets)
        {
            if (FindPrefabPath(new[] { asset }) != null) found.Add(asset);
            else missing.Add(asset);
        }

        string selectedNames = string.Join(", ", kitchenProps.Select(p => p.name).Take(18));
        string message =
            "Target area: kitchen objects only in Stage_2_rightRoom\n\n" +
            $"Kitchen footprint: {bounds.size.x:0.00}m wide x {bounds.size.z:0.00}m deep\n" +
            $"Estimated floor height: {floorY:0.00}\n\n" +
            "Objects to replace: " + selectedNames +
            (kitchenProps.Count > 18 ? $", ... (+{kitchenProps.Count - 18} more)" : "") +
            "\n\nOffice prefabs found: " + string.Join(", ", found) +
            (missing.Count > 0 ? "\nFallback models will be used for: " + string.Join(", ", missing) : "") +
            "\n\nBedroom, bathroom, lamps, radiators, doors, windows and all other rooms will remain unchanged. Nothing has been modified by Preview.";

        EditorUtility.DisplayDialog("Kitchen Office Preview", message, "OK");
        Selection.activeTransform = room;
        SceneView.FrameLastActiveSceneView();
    }

    [MenuItem("Tools/Gardien Furtif/Environment/Stage 2 Right Room/02 - Convert Into Secret Director Office")]
    public static void Convert()
    {
        Transform room = FindTargetRoom();
        if (room == null)
        {
            ShowMissingRoom();
            return;
        }

        if (!TryMeasureKitchen(room, out Bounds bounds, out float floorY))
        {
            EditorUtility.DisplayDialog("Secret Office",
                "Could not measure the selected room. Nothing was changed.", "OK");
            return;
        }

        if (bounds.size.x < 3.2f || bounds.size.z < 3.2f)
        {
            EditorUtility.DisplayDialog("Secret Office",
                $"The detected furniture area is only {bounds.size.x:0.00}m x {bounds.size.z:0.00}m. That is too small for this layout. Nothing was changed.", "OK");
            return;
        }

        List<Transform> kitchenProps = FindKitchenProps(room);
        if (kitchenProps.Count == 0)
        {
            EditorUtility.DisplayDialog("Secret Office",
                "No kitchen objects were identified. Nothing was changed.", "OK");
            return;
        }

        bool hasBackup = room.Find(BackupMarkerName) != null;
        string confirmText = hasBackup
            ? "Rebuild the secret office using the same kitchen-only area?"
            : "Replace only the kitchen appliances, cupboards and dining furniture with the director office?\n\nThe bed, bathroom, lamps, radiators and all other rooms will remain as they are.";

        if (!EditorUtility.DisplayDialog("Convert Kitchen to Secret Office", confirmText +
            "\n\nThe old kitchen objects will be kept under a hidden backup parent so they can be restored. No walls, doors, windows, player or other room objects will be changed.",
            "Convert Kitchen", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Convert Kitchen to Secret Director Office");

        Transform previous = room.Find(GeneratedName);
        if (previous != null)
            Undo.DestroyObjectImmediate(previous.gameObject);

        // Move only identified kitchen props below a backup marker and deactivate them.
        // The original bedroom, bathroom and other props stay at their existing hierarchy paths.
        if (!hasBackup)
        {
            GameObject marker = new GameObject(BackupMarkerName);
            Undo.RegisterCreatedObjectUndo(marker, "Create kitchen furniture backup");
            marker.transform.SetParent(room, false);
            marker.transform.localPosition = Vector3.zero;
            marker.transform.localRotation = Quaternion.identity;
            marker.transform.localScale = Vector3.one;

            foreach (Transform kitchenProp in kitchenProps)
            {
                if (kitchenProp == null) continue;
                Undo.SetTransformParent(kitchenProp, marker.transform, "Store original kitchen prop");
                Undo.RecordObject(kitchenProp.gameObject, "Hide original kitchen prop");
                kitchenProp.gameObject.SetActive(false);
                EditorUtility.SetDirty(kitchenProp.gameObject);
            }
        }

        GameObject generated = new GameObject(GeneratedName);
        Undo.RegisterCreatedObjectUndo(generated, "Create secret office");
        generated.transform.SetParent(room, false);
        generated.transform.localPosition = Vector3.zero;
        generated.transform.localRotation = Quaternion.identity;
        generated.transform.localScale = Vector3.one;

        EnsureMaterialFolder();
        int prefabCount = 0;
        List<string> used = new List<string>();

        float width = bounds.size.x;
        float depth = bounds.size.z;
        float margin = Mathf.Clamp(Mathf.Min(width, depth) * 0.07f, 0.28f, 0.55f);
        float cx = bounds.center.x;
        float cz = bounds.center.z;

        float deskW = Mathf.Clamp(width * 0.40f, 1.35f, 2.15f);
        float deskD = Mathf.Clamp(depth * 0.17f, 0.68f, 0.95f);
        float deskZ = cz + depth * 0.23f;

        // Main director workstation.
        GameObject desk = Spawn(generated.transform, new[] { "Desk2", "Desk1" }, "Director_ExecutiveDesk",
            new Vector3(cx, floorY, deskZ), 180f, new Vector3(deskW, 1.08f, deskD), floorY,
            "desk", ref prefabCount, used);
        float deskTop = GetBounds(desk).max.y;

        Spawn(generated.transform, new[] { "OfficeChair" }, "Director_ExecutiveChair",
            new Vector3(cx, floorY, deskZ - deskD * 0.95f), 0f, new Vector3(0.75f, 1.25f, 0.75f), floorY,
            "chair", ref prefabCount, used);

        Spawn(generated.transform, new[] { "PC" }, "Director_Computer",
            new Vector3(cx + deskW * 0.19f, deskTop, deskZ), 180f, new Vector3(0.55f, 0.65f, 0.48f), deskTop,
            "pc", ref prefabCount, used);

        Spawn(generated.transform, new[] { "DeskLight" }, "Executive_DeskLamp",
            new Vector3(cx - deskW * 0.31f, deskTop, deskZ - deskD * 0.05f), 0f, new Vector3(0.28f, 0.48f, 0.28f), deskTop,
            "lamp", ref prefabCount, used);

        Spawn(generated.transform, new[] { "DeskPrinter" }, "Director_Printer",
            new Vector3(cx + deskW * 0.31f, deskTop, deskZ - deskD * 0.08f), 0f, new Vector3(0.44f, 0.36f, 0.42f), deskTop,
            "printer", ref prefabCount, used);

        Spawn(generated.transform, new[] { "PCCase", "PC Case" }, "Director_ComputerTower",
            new Vector3(cx + deskW * 0.40f, floorY, deskZ - deskD * 0.30f), 0f, new Vector3(0.34f, 0.52f, 0.42f), floorY,
            "small", ref prefabCount, used);

        Spawn(generated.transform, new[] { "BookPile4", "BookPile3", "BookPile2", "BookPile1" }, "Confidential_Documents",
            new Vector3(cx - deskW * 0.08f, deskTop, deskZ + deskD * 0.14f), 0f, new Vector3(0.38f, 0.24f, 0.30f), deskTop,
            "books", ref prefabCount, used);

        Spawn(generated.transform, new[] { "PenHolder" }, "Desk_PenHolder",
            new Vector3(cx - deskW * 0.32f, deskTop, deskZ + deskD * 0.18f), 0f, new Vector3(0.18f, 0.22f, 0.18f), deskTop,
            "small", ref prefabCount, used);

        Spawn(generated.transform, new[] { "CoffePot", "CoffeePot", "Mug" }, "Director_Coffee",
            new Vector3(cx + deskW * 0.06f, deskTop, deskZ - deskD * 0.22f), 0f, new Vector3(0.20f, 0.22f, 0.20f), deskTop,
            "small", ref prefabCount, used);

        // Full-height library with visible books on every shelf.
        GameObject bookshelf = Spawn(generated.transform, new[] { "Shelves" }, "Director_Bookshelves_FullOfBooks",
            new Vector3(bounds.min.x + margin + 0.25f, floorY, cz), 90f,
            new Vector3(Mathf.Clamp(depth * 0.48f, 1.45f, 2.20f), 1.95f, 0.42f), floorY,
            "shelf", ref prefabCount, used);
        PopulateBookshelf(generated.transform, GetBounds(bookshelf), floorY);

        // Secure filing cabinet beside the bookshelf.
        Spawn(generated.transform, new[] { "BigDrawer", "Drawer3", "Drawer2" }, "Confidential_FileCabinet",
            new Vector3(bounds.max.x - margin - 0.28f, floorY, cz + depth * 0.04f), -90f,
            new Vector3(0.72f, 1.05f, 0.52f), floorY,
            "cabinet", ref prefabCount, used);

        // Compact executive rug and one discreet plant; keep the kitchen-office walk path clear.
        CreateCarpet(generated.transform, new Vector3(cx, floorY + 0.012f, cz - depth * 0.12f),
            width * 0.62f, depth * 0.52f);

        if (width >= 4.0f && depth >= 4.0f)
        {
            Spawn(generated.transform, new[] { "DeskPlant", "Plant2", "Plant1" }, "Office_Plant_Corner",
                new Vector3(bounds.max.x - margin, floorY, bounds.min.z + margin), 0f,
                new Vector3(0.38f, 0.78f, 0.38f), floorY, "plant", ref prefabCount, used);
        }

        Spawn(generated.transform, new[] { "Clock" }, "Director_WallClock",
            new Vector3(cx, floorY + 1.78f, bounds.min.z + 0.10f), 0f,
            new Vector3(0.34f, 0.34f, 0.10f), floorY + 1.60f, "small", ref prefabCount, used);

        CreateOfficeLight(generated.transform, new Vector3(cx, floorY + 2.30f, cz));

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.SetDirty(room.gameObject);
        Selection.activeGameObject = generated;
        SceneView.FrameLastActiveSceneView();
        Undo.CollapseUndoOperations(undoGroup);

        EditorUtility.DisplayDialog("Secret Director Office Created",
            "The kitchen area inside Stage_2_rightRoom has been converted into the Secret Director Office.\n\n" +
            $"Office prefabs instantiated: {prefabCount}\n" +
            "Assets used: " + (used.Count > 0 ? string.Join(", ", used.Distinct()) : "procedural fallback models") +
            "\n\nOriginal room furniture is kept inactive. Use menu 03 to restore it.",
            "Excellent!");
    }

    [MenuItem("Tools/Gardien Furtif/Environment/Stage 2 Right Room/03 - Restore Original Room Furniture")]
    public static void RestoreOriginal()
    {
        Transform room = FindTargetRoom();
        if (room == null)
        {
            ShowMissingRoom();
            return;
        }

        if (!EditorUtility.DisplayDialog("Restore Stage_2_rightRoom",
            "Remove the generated office and restore only the original kitchen objects?", "Restore", "Cancel"))
            return;

        Transform generated = room.Find(GeneratedName);
        if (generated != null)
            Undo.DestroyObjectImmediate(generated.gameObject);

        Transform marker = room.Find(BackupMarkerName);
        if (marker != null)
        {
            List<Transform> originals = new List<Transform>();
            for (int i = 0; i < marker.childCount; i++)
                originals.Add(marker.GetChild(i));

            foreach (Transform original in originals)
            {
                if (original == null) continue;
                Undo.SetTransformParent(original, room, "Restore original kitchen prop");
                Undo.RecordObject(original.gameObject, "Reactivate original kitchen prop");
                original.gameObject.SetActive(true);
                EditorUtility.SetDirty(original.gameObject);
            }
            Undo.DestroyObjectImmediate(marker.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeTransform = room;
        EditorUtility.DisplayDialog("Kitchen Restored",
            "Original kitchen objects have been restored. The bedroom, bathroom and rest of the house were never changed.", "OK");
    }

    private static Transform FindTargetRoom()
    {
        Scene active = SceneManager.GetActiveScene();
        Transform best = null;
        foreach (Transform candidate in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (candidate == null || candidate.name != TargetRoomName) continue;
            if (!candidate.gameObject.scene.IsValid() || candidate.gameObject.scene != active) continue;
            if (candidate.parent != null && candidate.parent.name == "Props")
            {
                if (candidate.root.name == "Office_Heist") return candidate;
                best = candidate;
            }
        }
        return best;
    }

    private static bool IsKitchenAnchorName(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return false;
        return objectName == "Fridge_1" ||
               objectName == "Oven_1" ||
               objectName == "Table_1" ||
               objectName == "Chair_1" ||
               objectName == "Shelves_1";
    }

    private static List<Transform> FindKitchenProps(Transform room)
    {
        List<Transform> result = new List<Transform>();
        Transform source = room.Find(BackupMarkerName) ?? room;

        Transform fridge = null;
        Transform oven = null;
        for (int i = 0; i < source.childCount; i++)
        {
            Transform child = source.GetChild(i);
            if (child.name == "Fridge_1") fridge = child;
            else if (child.name == "Oven_1") oven = child;
        }

        // Use the refrigerator and oven as reliable anchors for the kitchen zone.
        // If one is missing, the other is sufficient; never guess a whole-room conversion.
        if (fridge == null && oven == null)
            return result;

        Vector3 kitchenCenter = fridge != null && oven != null
            ? (fridge.position + oven.position) * 0.5f
            : (fridge != null ? fridge.position : oven.position);

        const float kitchenRadius = 4.6f;

        for (int i = 0; i < source.childCount; i++)
        {
            Transform child = source.GetChild(i);
            if (child == null || child.name == GeneratedName || child.name == BackupMarkerName)
                continue;

            bool anchor = IsKitchenAnchorName(child.name);
            bool kitchenCabinet = child.name.StartsWith("Cabinet_", StringComparison.OrdinalIgnoreCase) &&
                                  child.name.IndexOf("Bathroom", StringComparison.OrdinalIgnoreCase) < 0 &&
                                  child.name.IndexOf("BathRoom", StringComparison.OrdinalIgnoreCase) < 0 &&
                                  Vector3.Distance(new Vector3(child.position.x, kitchenCenter.y, child.position.z), kitchenCenter) <= kitchenRadius;
            bool kitchenWoodPart = child.name.StartsWith("WoodPart", StringComparison.OrdinalIgnoreCase) &&
                                   Vector3.Distance(new Vector3(child.position.x, kitchenCenter.y, child.position.z), kitchenCenter) <= kitchenRadius;

            if (anchor || kitchenCabinet || kitchenWoodPart)
                result.Add(child);
        }

        return result;
    }

    private static bool TryMeasureKitchen(Transform room, out Bounds bounds, out float floorY)
    {
        bounds = new Bounds();
        floorY = room.position.y;
        bool hasBounds = false;
        List<float> bottomHeights = new List<float>();
        List<Transform> kitchenProps = FindKitchenProps(room);

        foreach (Transform child in kitchenProps)
        {
            if (child == null) continue;

            Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
            bool foundChild = false;
            Bounds childBounds = new Bounds();
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                Bounds b = renderer.bounds;
                if (!foundChild) { childBounds = b; foundChild = true; }
                else childBounds.Encapsulate(b);

                if (!hasBounds) { bounds = b; hasBounds = true; }
                else bounds.Encapsulate(b);
            }

            if (foundChild)
                bottomHeights.Add(childBounds.min.y);
            else
            {
                Collider[] colliders = child.GetComponentsInChildren<Collider>(true);
                bool foundCollider = false;
                Bounds colliderBounds = new Bounds();
                foreach (Collider collider in colliders)
                {
                    if (collider == null) continue;
                    Bounds b = collider.bounds;
                    if (!foundCollider) { colliderBounds = b; foundCollider = true; }
                    else colliderBounds.Encapsulate(b);
                    if (!hasBounds) { bounds = b; hasBounds = true; }
                    else bounds.Encapsulate(b);
                }
                if (foundCollider) bottomHeights.Add(colliderBounds.min.y);
            }
        }

        if (!hasBounds) return false;

        bottomHeights.Sort();
        if (bottomHeights.Count > 0)
        {
            int index = Mathf.Clamp(Mathf.FloorToInt((bottomHeights.Count - 1) * 0.20f), 0, bottomHeights.Count - 1);
            floorY = bottomHeights[index];
        }
        else floorY = bounds.min.y;

        return true;
    }

    private static string FindPrefabPath(string[] aliases)
    {
        foreach (string alias in aliases)
        {
            string[] guids = AssetDatabase.FindAssets(alias + " t:Prefab");
            List<string> matches = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !string.IsNullOrEmpty(path))
                .Where(path =>
                {
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    string normalizedFile = new string(file.Where(char.IsLetterOrDigit).ToArray());
                    string normalizedAlias = new string(alias.Where(char.IsLetterOrDigit).ToArray());
                    return normalizedFile.IndexOf(normalizedAlias, StringComparison.OrdinalIgnoreCase) >= 0;
                })
                .OrderByDescending(path => path.IndexOf("OfficeEssentials", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           path.IndexOf("FOB_Props", StringComparison.OrdinalIgnoreCase) >= 0)
                .ThenBy(path => path.Length)
                .ToList();

            if (matches.Count > 0) return matches[0];
        }
        return null;
    }

    private static GameObject Spawn(
        Transform parent, string[] aliases, string objectName, Vector3 worldPosition, float yaw,
        Vector3 targetSize, float baseY, string fallbackKind, ref int prefabCount, List<string> used)
    {
        GameObject instance = null;
        string path = FindPrefabPath(aliases);
        if (!string.IsNullOrEmpty(path))
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
                if (instance != null)
                {
                    Undo.RegisterCreatedObjectUndo(instance, "Create " + objectName);
                    prefabCount++;
                    used.Add(System.IO.Path.GetFileNameWithoutExtension(path));
                }
            }
        }

        if (instance == null)
        {
            instance = CreateFallback(parent, objectName, fallbackKind);
            Undo.RegisterCreatedObjectUndo(instance, "Create " + objectName);
            used.Add(objectName + " (fallback)");
        }

        instance.name = objectName;
        instance.transform.SetParent(parent, true);
        instance.transform.SetPositionAndRotation(worldPosition, Quaternion.Euler(0f, yaw, 0f));

        if (TryGetBounds(instance, out Bounds current))
        {
            Vector3 size = current.size;
            float fit = Mathf.Min(
                targetSize.x / Mathf.Max(size.x, 0.01f),
                targetSize.y / Mathf.Max(size.y, 0.01f),
                targetSize.z / Mathf.Max(size.z, 0.01f));
            fit = Mathf.Clamp(fit, 0.02f, 8f);
            instance.transform.localScale *= fit;
        }

        if (TryGetBounds(instance, out Bounds placed))
            instance.transform.position += Vector3.up * (baseY - placed.min.y);

        EditorUtility.SetDirty(instance);
        return instance;
    }

    private static bool TryGetBounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds();
        bool found = false;
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (!found)
        {
            foreach (Collider collider in go.GetComponentsInChildren<Collider>(true))
            {
                if (collider == null) continue;
                if (!found) { bounds = collider.bounds; found = true; }
                else bounds.Encapsulate(collider.bounds);
            }
        }
        return found;
    }

    private static Bounds GetBounds(GameObject go)
    {
        return TryGetBounds(go, out Bounds b) ? b : new Bounds(go.transform.position, Vector3.one * 0.1f);
    }

    private static void EnsureMaterialFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            AssetDatabase.CreateFolder("Assets", "Generated");
        if (!AssetDatabase.IsValidFolder("Assets/Generated/Stage2RightRoomOffice"))
            AssetDatabase.CreateFolder("Assets/Generated", "Stage2RightRoomOffice");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Generated/Stage2RightRoomOffice", "Materials");
    }

    private static Material GetMaterial(string name, Color color)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject CreateFallback(Transform parent, string name, string kind)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        Material wood = GetMaterial("Office_Walnut", new Color(0.22f, 0.12f, 0.065f));
        Material dark = GetMaterial("Office_Charcoal", new Color(0.075f, 0.09f, 0.11f));
        Material fabric = GetMaterial("Office_Leather", new Color(0.14f, 0.17f, 0.20f));
        Material metal = GetMaterial("Office_Metal", new Color(0.38f, 0.42f, 0.45f));
        Material screen = GetMaterial("Office_Screen", new Color(0.025f, 0.20f, 0.25f));
        Material green = GetMaterial("Office_Green", new Color(0.12f, 0.30f, 0.16f));
        Material paper = GetMaterial("Office_Paper", new Color(0.84f, 0.81f, 0.72f));

        if (kind == "desk")
        {
            Cube(root.transform, "Walnut desktop", new Vector3(0f, 0.78f, 0f), new Vector3(1.9f, 0.12f, 0.82f), wood);
            Cube(root.transform, "Drawer pedestal", new Vector3(-0.68f, 0.39f, 0f), new Vector3(0.38f, 0.72f, 0.68f), dark);
            Cube(root.transform, "Right desk leg", new Vector3(0.78f, 0.38f, 0f), new Vector3(0.08f, 0.72f, 0.72f), metal);
        }
        else if (kind == "chair" || kind == "lounge")
        {
            Cube(root.transform, "Seat", new Vector3(0f, 0.48f, 0f), new Vector3(0.62f, 0.16f, 0.62f), fabric);
            Cube(root.transform, "Back", new Vector3(0f, 0.90f, 0.24f), new Vector3(0.62f, 0.78f, 0.14f), fabric);
            Cube(root.transform, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(0.48f, 0.12f, 0.48f), metal);
        }
        else if (kind == "pc")
        {
            Cube(root.transform, "Monitor", new Vector3(0f, 0.34f, 0.06f), new Vector3(0.48f, 0.32f, 0.055f), dark);
            Cube(root.transform, "Screen", new Vector3(0f, 0.34f, 0.027f), new Vector3(0.43f, 0.27f, 0.012f), screen);
            Cube(root.transform, "Monitor stand", new Vector3(0f, 0.14f, 0.06f), new Vector3(0.10f, 0.18f, 0.10f), metal);
            Cube(root.transform, "Keyboard", new Vector3(0f, 0.03f, -0.20f), new Vector3(0.38f, 0.025f, 0.12f), dark);
        }
        else if (kind == "shelf")
        {
            Cube(root.transform, "Shelf backing", new Vector3(0f, 1.0f, 0.02f), new Vector3(1.55f, 1.95f, 0.05f), dark);
            for (int i = 0; i < 5; i++)
                Cube(root.transform, "Walnut shelf " + i, new Vector3(0f, 0.12f + i * 0.43f, -0.12f), new Vector3(1.60f, 0.055f, 0.34f), wood);
            Cube(root.transform, "Left post", new Vector3(-0.78f, 1f, -0.12f), new Vector3(0.06f, 2f, 0.36f), wood);
            Cube(root.transform, "Right post", new Vector3(0.78f, 1f, -0.12f), new Vector3(0.06f, 2f, 0.36f), wood);
        }
        else if (kind == "table")
        {
            Cube(root.transform, "Briefing tabletop", new Vector3(0f, 0.43f, 0f), new Vector3(1.0f, 0.08f, 0.68f), wood);
            Cube(root.transform, "Briefing table base", new Vector3(0f, 0.20f, 0f), new Vector3(0.70f, 0.38f, 0.42f), dark);
        }
        else if (kind == "cabinet")
        {
            Cube(root.transform, "Secure file cabinet", new Vector3(0f, 0.50f, 0f), new Vector3(0.72f, 1.0f, 0.52f), dark);
            for (int i = 0; i < 4; i++)
                Cube(root.transform, "Drawer " + i, new Vector3(0f, 0.20f + i * 0.22f, -0.27f), new Vector3(0.63f, 0.18f, 0.025f), metal);
        }
        else if (kind == "plant")
        {
            Cube(root.transform, "Plant pot", new Vector3(0f, 0.18f, 0f), new Vector3(0.34f, 0.36f, 0.34f), wood);
            Cube(root.transform, "Plant foliage", new Vector3(0f, 0.68f, 0f), new Vector3(0.62f, 0.76f, 0.62f), green);
        }
        else if (kind == "lamp")
        {
            Cube(root.transform, "Lamp base", new Vector3(0f, 0.035f, 0f), new Vector3(0.20f, 0.07f, 0.20f), metal);
            Cube(root.transform, "Lamp stem", new Vector3(0f, 0.22f, 0f), new Vector3(0.035f, 0.34f, 0.035f), metal);
            Cube(root.transform, "Lamp shade", new Vector3(0f, 0.43f, 0f), new Vector3(0.25f, 0.14f, 0.25f), wood);
        }
        else if (kind == "printer")
        {
            Cube(root.transform, "Printer body", new Vector3(0f, 0.17f, 0f), new Vector3(0.42f, 0.34f, 0.40f), dark);
            Cube(root.transform, "Printer paper", new Vector3(0f, 0.36f, 0.03f), new Vector3(0.27f, 0.025f, 0.20f), paper);
        }
        else if (kind == "books")
        {
            Cube(root.transform, "Confidential folder", new Vector3(0f, 0.035f, 0f), new Vector3(0.36f, 0.07f, 0.27f), wood);
            Cube(root.transform, "Paper pages", new Vector3(0f, 0.075f, 0f), new Vector3(0.32f, 0.025f, 0.23f), paper);
        }
        else
        {
            Cube(root.transform, "Office accessory", new Vector3(0f, 0.12f, 0f), new Vector3(0.24f, 0.24f, 0.20f), metal);
        }
        return root;
    }

    private static void Cube(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localScale = localScale;
        Renderer renderer = cube.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        Collider collider = cube.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
    }

    private static void PopulateBookshelf(Transform parent, Bounds shelfBounds, float floorY)
    {
        Material[] bookMaterials =
        {
            GetMaterial("Book_Spine_Burgundy", new Color(0.30f, 0.065f, 0.075f)),
            GetMaterial("Book_Spine_Navy", new Color(0.055f, 0.10f, 0.22f)),
            GetMaterial("Book_Spine_Forest", new Color(0.075f, 0.20f, 0.14f)),
            GetMaterial("Book_Spine_Walnut", new Color(0.26f, 0.13f, 0.065f)),
            GetMaterial("Book_Spine_Charcoal", new Color(0.10f, 0.11f, 0.13f)),
            GetMaterial("Book_Spine_Cream", new Color(0.72f, 0.65f, 0.48f))
        };

        bool alongX = shelfBounds.size.x >= shelfBounds.size.z;
        float span = (alongX ? shelfBounds.size.x : shelfBounds.size.z) * 0.78f;
        float bookWidth = Mathf.Clamp(span / 7.5f, 0.075f, 0.14f);
        float bookDepth = Mathf.Clamp(Mathf.Min(shelfBounds.size.x, shelfBounds.size.z) * 0.55f, 0.10f, 0.19f);
        float rowStart = (alongX ? shelfBounds.min.x : shelfBounds.min.z) +
                         (alongX ? shelfBounds.size.x : shelfBounds.size.z) * 0.12f;
        float yBase = floorY + 0.16f;

        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col < 7; col++)
            {
                float offset = rowStart + col * (span / 7f) + bookWidth * 0.5f;
                Vector3 position = alongX
                    ? new Vector3(offset, yBase + row * 0.35f + 0.15f, shelfBounds.center.z)
                    : new Vector3(shelfBounds.center.x, yBase + row * 0.37f + 0.16f, offset);

                GameObject book = GameObject.CreatePrimitive(PrimitiveType.Cube);
                book.name = $"ShelfBook_Row{row + 1}_{col + 1}";
                book.transform.SetParent(parent, true);
                book.transform.position = position;
                book.transform.rotation = Quaternion.Euler(0f, alongX ? 0f : 90f, 0f);
                float variedWidth = bookWidth * (0.78f + ((col + row) % 4) * 0.08f);
                book.transform.localScale = alongX
                    ? new Vector3(variedWidth, 0.30f, bookDepth)
                    : new Vector3(bookDepth, 0.30f, variedWidth);

                Renderer renderer = book.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = bookMaterials[(row + col) % bookMaterials.Length];

                Collider collider = book.GetComponent<Collider>();
                if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
                Undo.RegisterCreatedObjectUndo(book, "Fill director bookshelf with books");
            }
        }
    }

    private static void CreateCarpet(Transform parent, Vector3 position, float width, float depth)
    {
        GameObject carpet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carpet.name = "Executive_Area_Rug";
        carpet.transform.SetParent(parent, true);
        carpet.transform.SetPositionAndRotation(position, Quaternion.identity);
        carpet.transform.localScale = new Vector3(Mathf.Clamp(width, 2f, 4.4f), 0.025f, Mathf.Clamp(depth, 2f, 4.4f));
        Renderer renderer = carpet.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = GetMaterial("Office_DeepNavy_Rug", new Color(0.055f, 0.09f, 0.15f));
        Collider collider = carpet.GetComponent<Collider>();
        if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
        Undo.RegisterCreatedObjectUndo(carpet, "Create office rug");
    }

    private static void CreateOfficeLight(Transform parent, Vector3 position)
    {
        GameObject lightObject = new GameObject("SecretOffice_WarmCeilingLight");
        Undo.RegisterCreatedObjectUndo(lightObject, "Create office lighting");
        lightObject.transform.SetParent(parent, true);
        lightObject.transform.position = position;

        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.82f, 0.62f);
        light.intensity = 1.15f;
        light.range = 6.5f;
        light.shadows = LightShadows.None;
    }

    private static void ShowMissingRoom()
    {
        EditorUtility.DisplayDialog("Stage_2_rightRoom Not Found",
            "The active scene does not contain Stage_2_rightRoom under FOB_LOD > Props.\n\nOpen Office_Heist and try again.", "OK");
    }
}
#endif
