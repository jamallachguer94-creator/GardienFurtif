#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures the four selected, existing office props as mission collectibles.
/// This tool intentionally runs only in the dedicated AI test scene so the original
/// Office_Heist scene and both contributors' source work remain untouched.
/// </summary>
public static class MissionStoryLootSetup
{
    private const string TargetSceneName = "Office_Heist_AI_Test";
    private const string PickupRootName = "Mission_StoryPickups";

    private const string BookName = "(Prb)BookOpen";
    private const string PcCaseName = "(Prb)PCCase";
    private const string WaterDispenserName = "(Prb)WaterDispenser (1)";
    private const string ProjectorName = "(Prb)Projector";

    [MenuItem("Tools/Gardien Furtif/Mission/Configure Story Loot (AI Test)")]
    public static void ConfigureStoryLoot()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Mission Story Loot",
                "Stop Play Mode before configuring story loot.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != TargetSceneName)
        {
            EditorUtility.DisplayDialog("Mission Story Loot",
                "Open the dedicated Office_Heist_AI_Test scene first.\n\n" +
                "The original Office_Heist scene is deliberately protected.", "OK");
            return;
        }

        GameObject book = FindSceneObject(scene, BookName);
        GameObject pcCase = FindSceneObject(scene, PcCaseName);
        GameObject waterDispenser = FindSceneObject(scene, WaterDispenserName);
        GameObject projector = FindSceneObject(scene, ProjectorName);

        string missing = "";
        if (book == null) missing += "\n- " + BookName;
        if (pcCase == null) missing += "\n- " + PcCaseName;
        if (waterDispenser == null) missing += "\n- " + WaterDispenserName;
        if (projector == null) missing += "\n- " + ProjectorName;

        if (!string.IsNullOrEmpty(missing))
        {
            EditorUtility.DisplayDialog("Mission props not found",
                "The tool did not change anything. These exact objects were not found in the active scene:" +
                missing + "\n\nMake sure all four original props are present in Office_Heist_AI_Test.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Configure Gardien Furtif Story Loot");

        GameObject pickupRoot = FindSceneObject(scene, PickupRootName);
        if (pickupRoot == null)
        {
            pickupRoot = new GameObject(PickupRootName);
            Undo.RegisterCreatedObjectUndo(pickupRoot, "Create Mission Story Pickups");
        }

        MissionManager manager = FindSceneComponent<MissionManager>(scene);
        if (manager == null)
        {
            GameObject managerObject = FindSceneObject(scene, "MissionSystem");
            if (managerObject == null)
            {
                managerObject = new GameObject("MissionSystem");
                Undo.RegisterCreatedObjectUndo(managerObject, "Create MissionSystem");
            }

            manager = managerObject.GetComponent<MissionManager>();
            if (manager == null)
                manager = Undo.AddComponent<MissionManager>(managerObject);
        }

        ConfigureMainBookPickup(scene, pickupRoot.transform, book, manager);

        // The PC Case is required before the player can finish the mission.
        ConfigureLootPickup(pickupRoot.transform, pcCase,
            "LootPickup_PCCase",
            "loot_pc_case",
            "PC Case",
            "Secure the PC Case",
            true,
            "Press E to steal the PC Case",
            "PC Case secured.",
            450);

        // These two items are optional side loot.
        ConfigureLootPickup(pickupRoot.transform, waterDispenser,
            "LootPickup_WaterDispenser",
            "loot_water_dispenser",
            "Water Dispenser",
            "Collect the Water Dispenser",
            false,
            "Press E to collect the Water Dispenser",
            "Water Dispenser collected.",
            150);

        ConfigureLootPickup(pickupRoot.transform, projector,
            "LootPickup_Projector",
            "loot_projector",
            "Projector",
            "Collect the Projector",
            false,
            "Press E to steal the Projector",
            "Projector secured.",
            350);

        ConfigureManagerReferences(scene, manager);

        // Remove only the three known placeholder cubes created by the old sample-loot
        // helper. Other gameplay markers and all original office props are preserved.
        RemoveOldSampleLootPlaceholders(scene);

        // Keep the objective panel hidden entirely, while leaving its tracker
        // component active for mission state, loot progress and interaction prompts.
        GameObject trackerPanel = FindSceneObject(scene, "ObjectiveTrackerPanel");
        if (trackerPanel != null)
        {
            CanvasGroup group = trackerPanel.GetComponent<CanvasGroup>();
            if (group == null)
                group = Undo.AddComponent<CanvasGroup>(trackerPanel);
            Undo.RecordObject(group, "Hide Mission Objective Panel");
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            trackerPanel.SetActive(true);
            EditorUtility.SetDirty(group);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = pickupRoot;

        Debug.Log("[MissionStoryLootSetup] Configured BookOpen as the main dossier, " +
                  "PCCase as required loot, and WaterDispenser + Projector as optional loot. " +
                  "Original prop models were preserved. Saved scene with Ctrl+S.");

        EditorUtility.DisplayDialog("Story loot configured",
            "The four original props are now mission pickups:\n\n" +
            "MAIN OBJECTIVE: Open Book\n" +
            "REQUIRED LOOT: PC Case\n" +
            "OPTIONAL LOOT: Water Dispenser, Projector\n\n" +
            "Old generated sample cubes were removed from GameplayMarkers/LootSpawnPoints.\n" +
            "The original prop models were kept unchanged.\n\n" +
            "Save this test scene with Ctrl+S, then test the pickups in Play Mode.", "OK");
    }

    private static void ConfigureMainBookPickup(Scene scene, Transform pickupParent, GameObject book, MissionManager manager)
    {
        GameObject triggerObject = GetOrCreateTriggerObject(scene, pickupParent, "MissionPickup_BookOpen", book);
        SphereCollider trigger = EnsureTriggerCollider(triggerObject, CalculatePickupRadius(book));
        MissionFilePickup pickup = triggerObject.GetComponent<MissionFilePickup>();
        if (pickup == null)
            pickup = Undo.AddComponent<MissionFilePickup>(triggerObject);

        Undo.RecordObject(pickup, "Configure Open Book Mission Pickup");
        pickup.interactKey = KeyCode.E;
        pickup.prompt = "Press E to secure the Open Book";
        pickup.displayName = "Open Book";
        pickup.visualRoot = book;
        pickup.markerOffset = new Vector3(0f, 0.85f, 0f);
        pickup.autoCreateWorldMarker = true;

        if (manager != null)
            manager.filePickup = pickup;

        EditorUtility.SetDirty(pickup);
        EditorUtility.SetDirty(trigger);
    }

    private static void ConfigureLootPickup(
        Transform pickupParent,
        GameObject visual,
        string triggerName,
        string lootId,
        string displayName,
        string objectiveText,
        bool required,
        string prompt,
        string collectedMessage,
        int value)
    {
        GameObject triggerObject = GetOrCreateTriggerObject(visual.scene, pickupParent, triggerName, visual);
        SphereCollider trigger = EnsureTriggerCollider(triggerObject, CalculatePickupRadius(visual));
        LootCollectible collectible = triggerObject.GetComponent<LootCollectible>();
        if (collectible == null)
            collectible = Undo.AddComponent<LootCollectible>(triggerObject);

        Undo.RecordObject(collectible, "Configure " + displayName + " Loot");
        collectible.ConfigureStoryCollectible(
            lootId,
            displayName,
            objectiveText,
            required,
            visual,
            prompt,
            collectedMessage,
            value);

        EditorUtility.SetDirty(collectible);
        EditorUtility.SetDirty(trigger);
    }

    private static GameObject GetOrCreateTriggerObject(Scene scene, Transform parent, string name, GameObject visual)
    {
        GameObject triggerObject = FindSceneObject(scene, name);
        if (triggerObject == null)
        {
            triggerObject = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(triggerObject, "Create " + name);
        }

        if (triggerObject.transform.parent != parent)
            Undo.SetTransformParent(triggerObject.transform, parent, "Parent " + name);

        Bounds bounds = CalculateWorldBounds(visual);
        triggerObject.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
        triggerObject.transform.localScale = Vector3.one;
        triggerObject.SetActive(true);
        return triggerObject;
    }

    private static SphereCollider EnsureTriggerCollider(GameObject target, float radius)
    {
        SphereCollider sphere = target.GetComponent<SphereCollider>();
        if (sphere == null)
            sphere = Undo.AddComponent<SphereCollider>(target);

        Undo.RecordObject(sphere, "Configure Story Loot Trigger");
        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        sphere.radius = radius;

        Rigidbody body = target.GetComponent<Rigidbody>();
        if (body == null)
            body = Undo.AddComponent<Rigidbody>(target);

        Undo.RecordObject(body, "Configure Story Loot Trigger Rigidbody");
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;

        return sphere;
    }

    private static float CalculatePickupRadius(GameObject target)
    {
        Bounds bounds = CalculateWorldBounds(target);
        float horizontalExtent = Mathf.Max(bounds.extents.x, bounds.extents.z);
        return Mathf.Clamp(horizontalExtent + 0.55f, 0.85f, 1.3f);
    }

    private static Bounds CalculateWorldBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        Bounds bounds = new Bounds(target.transform.position, Vector3.one * 0.25f);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
    }

    private static void ConfigureManagerReferences(Scene scene, MissionManager manager)
    {
        if (manager == null) return;

        GameObject player = FindSceneObject(scene, "Ch32_Player");
        if (player == null)
        {
            try
            {
                GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
                if (taggedPlayer != null && taggedPlayer.scene == scene)
                    player = taggedPlayer;
            }
            catch (UnityException) { }
        }

        if (player != null)
            manager.player = player;

        LootManager lootManager = FindSceneComponent<LootManager>(scene);
        if (lootManager == null)
        {
            lootManager = manager.GetComponent<LootManager>();
            if (lootManager == null)
                lootManager = Undo.AddComponent<LootManager>(manager.gameObject);
        }

        manager.lootManager = lootManager;
        manager.filePickup = FindSceneComponent<MissionFilePickup>(scene);

        MissionExitZone exitZone = FindSceneComponent<MissionExitZone>(scene);
        if (exitZone == null)
        {
            Transform exitMarker = FindSceneTransform(scene, "Mission_ExitPoint");
            if (exitMarker == null)
            {
                // The imported three-level office scene has no mission exit marker.
                // Place the extraction zone just outside the existing double entrance doors.
                GameObject markerObject = new GameObject("Mission_ExitPoint");
                Undo.RegisterCreatedObjectUndo(markerObject, "Create Main Entrance Exit Marker");
                markerObject.transform.SetPositionAndRotation(
                    new Vector3(9.98f, 0.84f, 15.55f),
                    Quaternion.identity);
                exitMarker = markerObject.transform;
            }

            if (exitMarker != null)
            {
                GameObject exitObject = FindSceneObject(scene, "Mission_ExitZone");
                if (exitObject == null)
                {
                    exitObject = new GameObject("Mission_ExitZone");
                    Undo.RegisterCreatedObjectUndo(exitObject, "Create Mission Exit Zone");
                }

                exitObject.transform.SetPositionAndRotation(exitMarker.position, exitMarker.rotation);
                BoxCollider box = exitObject.GetComponent<BoxCollider>();
                if (box == null)
                    box = Undo.AddComponent<BoxCollider>(exitObject);
                box.isTrigger = true;
                box.center = new Vector3(0f, 1.15f, 0f);
                box.size = new Vector3(2.6f, 2.3f, 2.6f);

                exitZone = exitObject.GetComponent<MissionExitZone>();
                if (exitZone == null)
                    exitZone = Undo.AddComponent<MissionExitZone>(exitObject);
            }
        }

        manager.exitZone = exitZone;
        manager.guideUI = FindSceneComponent<MissionGuideUI>(scene);
        manager.objectiveTracker = FindSceneComponent<MissionObjectiveTracker>(scene);
        manager.resultsUI = FindSceneComponent<MissionResultsUI>(scene);

        EditorUtility.SetDirty(manager);
        if (lootManager != null) EditorUtility.SetDirty(lootManager);
    }

    private static void RemoveOldSampleLootPlaceholders(Scene scene)
    {
        GameObject gameplayMarkers = FindSceneObject(scene, "GameplayMarkers");
        if (gameplayMarkers == null) return;

        Transform lootRoot = gameplayMarkers.transform.Find("LootSpawnPoints");
        if (lootRoot == null) return;

        string[] oldNames =
        {
            "LootPoint_01_CashBundle",
            "LootPoint_02_Laptop",
            "LootPoint_03_ValuablePainting"
        };

        for (int i = 0; i < oldNames.Length; i++)
        {
            Transform child = lootRoot.Find(oldNames[i]);
            if (child != null)
                Undo.DestroyObjectImmediate(child.gameObject);
        }
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        Transform t = FindSceneTransform(scene, objectName);
        return t != null ? t.gameObject : null;
    }

    private static Transform FindSceneTransform(Scene scene, string objectName)
    {
        Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t.name != objectName) continue;
            if (!t.gameObject.scene.IsValid() || t.gameObject.scene != scene) continue;
            return t;
        }
        return null;
    }

    private static T FindSceneComponent<T>(Scene scene) where T : Component
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T component = all[i];
            if (component == null) continue;
            if (!component.gameObject.scene.IsValid() || component.gameObject.scene != scene) continue;
            return component;
        }
        return null;
    }
}
#endif
