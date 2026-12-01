#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures the four story items after their prefabs have been placed in Office_Heist.
/// A separate trigger child is used so the original prefab colliders remain untouched.
/// </summary>
public static class StoryCollectiblesSetup
{
    private sealed class ItemDefinition
    {
        public string prefabName;
        public string id;
        public string displayName;
        public string objectiveText;
        public bool required;
        public string interactionPrompt;
        public string collectedMessage;
        public string hierarchyLabel;
    }

    private static readonly ItemDefinition[] Items =
    {
        new ItemDefinition
        {
            prefabName = "BookOpen",
            id = "story_open_book",
            displayName = "Open Book",
            objectiveText = "Collect the Open Book (UPSTAIRS)",
            required = true,
            interactionPrompt = "Press E to collect the Open Book",
            collectedMessage = "Good. The Open Book is secured. Keep moving.",
            hierarchyLabel = "(Prb)BookOpen"
        },
        new ItemDefinition
        {
            prefabName = "PCCase",
            id = "story_pc_case",
            displayName = "PC Case",
            objectiveText = "Collect the PC Case (UPSTAIRS)",
            required = true,
            interactionPrompt = "Press E to collect the PC Case",
            collectedMessage = "The PC Case is secured. We are getting closer to the evidence.",
            hierarchyLabel = "(Prb)PCCase"
        },
        new ItemDefinition
        {
            prefabName = "Projector",
            id = "story_projector",
            displayName = "Projector",
            objectiveText = "Collect the Projector (OPTIONAL)",
            required = false,
            interactionPrompt = "Press E to collect the Projector",
            collectedMessage = "Optional item secured: the Projector. Nice work.",
            hierarchyLabel = "(Prb)Projector"
        },
        new ItemDefinition
        {
            prefabName = "TrashCan",
            id = "story_trash_can",
            displayName = "Trash Can",
            objectiveText = "Collect the Trash Can (OPTIONAL)",
            required = false,
            interactionPrompt = "Press E to collect the Trash Can",
            collectedMessage = "Optional item secured: the Trash Can.",
            hierarchyLabel = "(Prb)TrashCan"
        }
    };

    [MenuItem("Tools/Gardien Furtif/Mission/Story/01 - Audit Story Collectibles")]
    public static void Audit()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        List<string> report = new List<string>();
        List<string> missing = new List<string>();

        foreach (ItemDefinition item in Items)
        {
            List<GameObject> roots = FindSceneInstances(item, activeScene);
            if (roots.Count == 0)
            {
                missing.Add(item.hierarchyLabel);
                report.Add("MISSING: " + item.hierarchyLabel);
            }
            else
            {
                report.Add((item.required ? "REQUIRED: " : "OPTIONAL: ") +
                           item.displayName + " — " +
                           string.Join(", ", roots.Select(go => go.name)));
            }
        }

        string message = "Scene: " + activeScene.name + "\n\n" +
                         string.Join("\n", report) +
                         (missing.Count > 0
                             ? "\n\nPlace the missing prefabs in the intended rooms, then run Audit again."
                             : "\n\nAll four items are present. You can now run menu 02.");

        Debug.Log("[StoryCollectiblesSetup]\n" + message);
        EditorUtility.DisplayDialog("Story Collectibles Audit", message, "OK");
    }

    [MenuItem("Tools/Gardien Furtif/Mission/Story/03 - Create Story Mission Manager (Dialogue + Loot)")]
    public static void CreateStoryMissionManager()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Story Mission Manager",
                "Open the Office_Heist scene before creating the story manager.", "OK");
            return;
        }

        GameObject player = FindStoryPlayer();
        if (player == null)
        {
            EditorUtility.DisplayDialog("Story Mission Manager",
                "I could not find the player. Expected a GameObject named Ch32_Player or Player, or an object tagged Player.\n\nNothing was created. Check the player in the Hierarchy and try again.",
                "OK");
            return;
        }

        GameObject managerObject = FindSceneObject("_MissionManager");
        if (managerObject == null)
        {
            managerObject = new GameObject("_MissionManager");
            Undo.RegisterCreatedObjectUndo(managerObject, "Create Story Mission Manager");
        }

        MissionManager manager = managerObject.GetComponent<MissionManager>();
        if (manager == null)
            manager = Undo.AddComponent<MissionManager>(managerObject);

        if (managerObject.GetComponent<MissionHUD>() == null)
            Undo.AddComponent<MissionHUD>(managerObject);

        Undo.RecordObject(manager, "Assign story player and loot rules");
        manager.player = player;
        manager.RequireAllLootBeforeExit = false;

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = managerObject;

        EditorUtility.DisplayDialog("Story Mission Manager Created",
            "The story MissionManager is ready.\n\n" +
            "When you press Play, it will create the mission dialogue UI and discover the four configured collectibles.\n\n" +
            "IMPORTANT: the main dossier pickup and exit zone are not configured yet. We will add their real positions after deciding where they belong. This setup does not create fake markers or change the house.",
            "OK");
    }

    private static GameObject FindStoryPlayer()
    {
        GameObject player = GameObject.Find("Ch32_Player");
        if (player != null) return player;

        player = GameObject.Find("Player");
        if (player != null) return player;

        try
        {
            return GameObject.FindGameObjectWithTag("Player");
        }
        catch (UnityException)
        {
            return null;
        }
    }

    private static GameObject FindSceneObject(string objectName)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (Transform candidate in all)
        {
            if (candidate == null ||
                candidate.name != objectName ||
                !candidate.gameObject.scene.IsValid() ||
                candidate.gameObject.scene != SceneManager.GetActiveScene())
                continue;

            return candidate.gameObject;
        }
        return null;
    }

    [MenuItem("Tools/Gardien Furtif/Mission/Story/02 - Configure Story Collectibles")]
    public static void Configure()
    {
        Scene scene = SceneManager.GetActiveScene();
        int configured = 0;
        List<string> missing = new List<string>();
        List<string> configuredNames = new List<string>();

        foreach (ItemDefinition item in Items)
        {
            List<GameObject> roots = FindSceneInstances(item, scene);
            if (roots.Count == 0)
            {
                missing.Add(item.hierarchyLabel);
                continue;
            }

            foreach (GameObject root in roots)
            {
                ConfigureOne(root, item);
                configured++;
                configuredNames.Add(root.name);
            }
        }

        MissionManager manager = UnityEngine.Object.FindFirstObjectByType<MissionManager>();
        if (manager != null)
        {
            Undo.RecordObject(manager, "Set story mission loot rules");
            // Only the two required upstairs objects block the exit.
            manager.RequireAllLootBeforeExit = false;
            EditorUtility.SetDirty(manager);
        }
        else
        {
            Debug.LogWarning("[StoryCollectiblesSetup] MissionManager was not found. The collectibles were configured, but the mission manager still needs to be created.");
        }

        EditorSceneManager.MarkSceneDirty(scene);

        string message =
            $"Configured collectible instances: {configured}\n\n" +
            (configuredNames.Count > 0 ? string.Join("\n", configuredNames) : "No objects were configured.") +
            (missing.Count > 0
                ? "\n\nStill missing (drag these prefabs into their intended rooms):\n" + string.Join("\n", missing)
                : "\n\nAll four story collectibles are ready.") +
            "\n\nRequired for exit: Open Book + PC Case\nOptional: Projector + Trash Can";

        Debug.Log("[StoryCollectiblesSetup]\n" + message);
        EditorUtility.DisplayDialog("Story Collectibles Configured", message, "OK");
    }

    private static void ConfigureOne(GameObject root, ItemDefinition item)
    {
        if (root == null) return;

        Transform triggerTransform = root.transform.Find("StoryLootInteraction");
        GameObject triggerObject;

        if (triggerTransform == null)
        {
            triggerObject = new GameObject("StoryLootInteraction");
            Undo.RegisterCreatedObjectUndo(triggerObject, "Create story loot trigger");
            triggerObject.transform.SetParent(root.transform, false);
            triggerObject.transform.localPosition = Vector3.zero;
            triggerObject.transform.localRotation = Quaternion.identity;
            triggerObject.transform.localScale = Vector3.one;
        }
        else
        {
            triggerObject = triggerTransform.gameObject;
        }

        BoxCollider trigger = triggerObject.GetComponent<BoxCollider>();
        if (trigger == null)
            trigger = Undo.AddComponent<BoxCollider>(triggerObject);

        Undo.RecordObject(trigger, "Configure story loot trigger");
        trigger.isTrigger = true;
        trigger.enabled = true;
        bool hasBounds = CalculateLocalBounds(root.transform, out _, out Bounds localBounds);
        trigger.size = hasBounds
            ? Vector3.Max(localBounds.size * 1.12f, new Vector3(0.35f, 0.35f, 0.35f))
            : new Vector3(0.8f, 0.8f, 0.8f);

        // Center the separate trigger at the visible prop, which also keeps its world marker above the item.
        triggerObject.transform.localPosition = hasBounds ? localBounds.center : Vector3.zero;
        trigger.center = Vector3.zero;

        LootCollectible collectible = triggerObject.GetComponent<LootCollectible>();
        if (collectible == null)
            collectible = Undo.AddComponent<LootCollectible>(triggerObject);

        Undo.RecordObject(collectible, "Configure " + item.displayName);
        collectible.ConfigureStoryCollectible(
            item.id,
            item.displayName,
            item.objectiveText,
            item.required,
            root,
            item.interactionPrompt,
            item.collectedMessage);

        EditorUtility.SetDirty(trigger);
        EditorUtility.SetDirty(collectible);
        EditorUtility.SetDirty(root);

        if (PrefabUtility.IsPartOfPrefabInstance(trigger))
            PrefabUtility.RecordPrefabInstancePropertyModifications(trigger);
        if (PrefabUtility.IsPartOfPrefabInstance(collectible))
            PrefabUtility.RecordPrefabInstancePropertyModifications(collectible);
        if (PrefabUtility.IsPartOfPrefabInstance(root))
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
    }

    private static bool CalculateLocalBounds(Transform root, out bool hasBounds, out Bounds bounds)
    {
        hasBounds = false;
        bounds = new Bounds();

        Transform interactionRoot = root.Find("StoryLootInteraction");
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null ||
                (interactionRoot != null && renderer.transform.IsChildOf(interactionRoot)))
                continue;

            Bounds world = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));

                Vector3 local = root.InverseTransformPoint(corner);
                if (!hasBounds)
                {
                    bounds = new Bounds(local, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }
        }

        return hasBounds;
    }

    private static List<GameObject> FindSceneInstances(ItemDefinition item, Scene scene)
    {
        string target = Normalize(item.prefabName);
        HashSet<int> seen = new HashSet<int>();
        List<GameObject> results = new List<GameObject>();

        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        foreach (Transform candidate in all)
        {
            if (candidate == null ||
                !candidate.gameObject.scene.IsValid() ||
                candidate.gameObject.scene != scene ||
                !candidate.gameObject.activeInHierarchy)
                continue;

            string normalizedName = Normalize(candidate.name);
            if (!normalizedName.Contains(target))
                continue;

            GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(candidate.gameObject);
            GameObject root = prefabRoot != null ? prefabRoot : candidate.gameObject;

            if (root.scene != scene || !seen.Add(root.GetInstanceID()))
                continue;

            // Avoid accidentally selecting the whole building instead of the nested prop prefab.
            if (Normalize(root.name).Contains(target))
                results.Add(root);
        }

        return results;
    }

    private static string Normalize(string value)
    {
        return new string((value ?? string.Empty)
            .Where(char.IsLetterOrDigit)
            .ToArray())
            .ToLowerInvariant();
    }
}
#endif
