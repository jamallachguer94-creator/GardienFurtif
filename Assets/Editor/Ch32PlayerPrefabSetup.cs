#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates a separate Ch32 Player prefab without modifying the original Player prefab,
/// the source FBX, or the Office_Heist scene. A second command safely wires the active
/// Main Camera to a selected Ch32 Player instance.
/// </summary>
public static class Ch32PlayerPrefabSetup
{
    private const string ModelPath = "Assets/Prefabs/Characters/Player/Ch32_nonPBR.fbx";
    private const string ControllerPath =
        "Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller";
    private const string OutputPrefabPath =
        "Assets/Prefabs/Characters/Player/Ch32_Player.prefab";

    private const float TargetVisualHeight = 1.75f;
    private const float ControllerRadius = 0.26f;

    [MenuItem("Tools/Gardien Furtif/Player/03 - Create Ch32 Player Prefab")]
    public static void CreateCh32PlayerPrefab()
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            EditorUtility.DisplayDialog(
                "Create Ch32 Player",
                "Could not find the Ch32 model at:\n" + ModelPath +
                "\n\nNo files or scene objects were changed.",
                "OK");
            return;
        }

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);

        if (controller == null)
        {
            EditorUtility.DisplayDialog(
                "Create Ch32 Player",
                "The connected Animator Controller was not found. Run menu item 01 first.",
                "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(OutputPrefabPath) != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Replace Ch32 Player Prefab?",
                "A Ch32_Player.prefab already exists. Replace only this generated prefab? " +
                "The original Player.prefab, source FBX files and scene will remain untouched.",
                "Replace Generated Prefab",
                "Cancel");

            if (!replace)
                return;

            AssetDatabase.DeleteAsset(OutputPrefabPath);
        }

        GameObject root = null;
        GameObject visual = null;

        try
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
                throw new System.InvalidOperationException("There is no valid active scene.");

            root = new GameObject("Ch32_Player");
            root.tag = "Player";

            visual = PrefabUtility.InstantiatePrefab(modelAsset, activeScene) as GameObject;
            if (visual == null)
                throw new System.InvalidOperationException("Unity could not instantiate the Ch32 model.");

            visual.name = "Ch32_Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new System.InvalidOperationException("No Renderer was found in the Ch32 model.");

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            if (bounds.size.y < 0.1f)
                throw new System.InvalidOperationException("The Ch32 model has invalid height bounds.");

            float scaleFactor = TargetVisualHeight / bounds.size.y;
            if (scaleFactor < 0.05f || scaleFactor > 20f)
                throw new System.InvalidOperationException(
                    "The Ch32 model scale looks unusual (" + scaleFactor.ToString("F3") + "). " +
                    "No prefab was saved.");

            visual.transform.localScale = Vector3.one * scaleFactor;
            visual.transform.localPosition = new Vector3(
                -bounds.center.x * scaleFactor,
                -bounds.min.y * scaleFactor,
                -bounds.center.z * scaleFactor);

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
                .OfType<Avatar>()
                .FirstOrDefault(item => item != null && item.isHuman);

            if (avatar == null)
                throw new System.InvalidOperationException(
                    "No Humanoid Avatar was found in Ch32_nonPBR.fbx. Check its Rig tab.");

            Animator animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null)
                animator = visual.AddComponent<Animator>();

            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            CharacterController characterController = root.AddComponent<CharacterController>();
            characterController.height = TargetVisualHeight;
            characterController.radius = ControllerRadius;
            characterController.center = new Vector3(0f, TargetVisualHeight * 0.5f, 0f);
            characterController.slopeLimit = 45f;
            characterController.stepOffset = 0.3f;
            characterController.skinWidth = 0.06f;
            characterController.minMoveDistance = 0f;

            PlayerMovement movement = root.AddComponent<PlayerMovement>();
            SerializedObject movementObject = new SerializedObject(movement);
            SetFloat(movementObject, "standingHeight", TargetVisualHeight);
            SetVector3(movementObject, "standingCenter", characterController.center);
            SetFloat(movementObject, "capsuleRadius", ControllerRadius);

            Ch32PlayerAnimationBridge bridge = root.AddComponent<Ch32PlayerAnimationBridge>();
            SetObjectReference(movementObject, "animationBridge", bridge);
            movementObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject bridgeObject = new SerializedObject(bridge);
            SetObjectReference(bridgeObject, "playerMovement", movement);
            SetObjectReference(bridgeObject, "targetAnimator", animator);
            bridgeObject.ApplyModifiedPropertiesWithoutUndo();

            bridge.ResolveReferences();
            bridge.ValidateAnimatorParameters();

            // Keep the existing guard-hearing / stealth-footstep system on the new player.
            if (root.GetComponent<NoiseEmitter>() == null)
                root.AddComponent<NoiseEmitter>();

            bool success;
            PrefabUtility.SaveAsPrefabAsset(root, OutputPrefabPath, out success);
            if (!success)
                throw new System.InvalidOperationException("Unity did not confirm saving the Ch32 Player prefab.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Ch32 Player Prefab Created",
                "Created successfully:\n\n" + OutputPrefabPath +
                "\n\nIncluded:\n- Ch32 visual model and Humanoid Avatar" +
                "\n- Connected Animator Controller" +
                "\n- CharacterController" +
                "\n- PlayerMovement" +
                "\n- Ch32PlayerAnimationBridge" +
                "\n\nThe prefab is an asset only. The active scene and original Player prefab were not changed." +
                "\n\nDrag Ch32_Player.prefab into the Hierarchy when you are ready to place it.",
                "OK");

            Debug.Log("[Gardien Furtif] Ch32 Player prefab created: " + OutputPrefabPath);
        }
        catch (System.Exception exception)
        {
            Debug.LogError("[Gardien Furtif] Could not create Ch32 Player prefab: " + exception);
            EditorUtility.DisplayDialog(
                "Ch32 Player Prefab Not Created",
                exception.Message + "\n\nNo existing Player prefab or source FBX was modified.",
                "OK");
        }
        finally
        {
            if (root != null)
                Object.DestroyImmediate(root);
            else if (visual != null)
                Object.DestroyImmediate(visual);
        }
    }

    private static void SetObjectReference(SerializedObject serializedObject, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            throw new System.InvalidOperationException("Missing serialized field: " + propertyName);

        property.objectReferenceValue = value;
    }

    private static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            throw new System.InvalidOperationException("Missing serialized field: " + propertyName);

        property.floatValue = value;
    }

    private static void SetVector3(SerializedObject serializedObject, string propertyName, Vector3 value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
            throw new System.InvalidOperationException("Missing serialized field: " + propertyName);

        property.vector3Value = value;
    }

    [MenuItem("Tools/Gardien Furtif/Player/04 - Link Main Camera To Selected Ch32 Player")]
    public static void LinkMainCameraToSelectedPlayer()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog(
                "Link Ch32 Camera",
                "Select the Ch32_Player root in the Hierarchy first.",
                "OK");
            return;
        }

        PlayerMovement movement = selected.GetComponent<PlayerMovement>();
        if (movement == null)
            movement = selected.GetComponentInParent<PlayerMovement>();

        if (movement == null)
        {
            EditorUtility.DisplayDialog(
                "Link Ch32 Camera",
                "The selected object is not inside a Player root with PlayerMovement.",
                "OK");
            return;
        }

        Transform visualRoot = movement.transform.Find("Ch32_Visual");
        if (visualRoot == null)
        {
            visualRoot = movement.GetComponentInChildren<Animator>(true)?.transform;
        }

        if (visualRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Link Ch32 Camera",
                "Could not find the Ch32 visual model under the selected Player root.",
                "OK");
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            mainCamera = Object.FindFirstObjectByType<Camera>();

        if (mainCamera == null)
        {
            EditorUtility.DisplayDialog(
                "Link Ch32 Camera",
                "No Camera was found in the active scene. No camera was changed.",
                "OK");
            return;
        }

        PlayerCameraController cameraController =
            mainCamera.GetComponent<PlayerCameraController>();

        if (cameraController != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Update Main Camera Target?",
                "A PlayerCameraController already exists on " + mainCamera.name +
                ". Update its target to the selected Ch32 Player?",
                "Update Camera Target",
                "Cancel");

            if (!replace)
                return;
        }
        else
        {
            cameraController = Undo.AddComponent<PlayerCameraController>(mainCamera.gameObject);
        }

        Undo.RecordObject(cameraController, "Link Main Camera To Ch32 Player");

        SerializedObject cameraObject = new SerializedObject(cameraController);
        cameraObject.FindProperty("target").objectReferenceValue = movement.transform;
        cameraObject.FindProperty("playerMovement").objectReferenceValue = movement;
        cameraObject.FindProperty("visualRoot").objectReferenceValue = visualRoot;
        cameraObject.FindProperty("startInThirdPerson").boolValue = true;
        cameraObject.ApplyModifiedProperties();

        EditorUtility.SetDirty(cameraController);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

        EditorUtility.DisplayDialog(
            "Ch32 Camera Linked",
            "Main Camera is now linked to " + movement.name +
            ".\n\nDefault view: Third Person" +
            "\nPress V during Play Mode to toggle First Person." +
            "\nClick in Game view to lock the mouse; press Escape to release it.",
            "OK");
    }
}
#endif
