#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-click, non-destructive setup for the Ch32 player in the active scene.
/// It assigns the connected controller, repairs references, links Main Camera,
/// and disables (but never deletes) the legacy Player object.
/// </summary>
public static class Ch32PlayerSceneConfigurator
{
    private const string PlayerRootName = "Ch32_Player";
    private const string LegacyPlayerName = "Player";
    private const string VisualRootName = "Ch32_Visual";
    private const string ModelPath = "Assets/Prefabs/Characters/Player/Ch32_nonPBR.fbx";
    private const string ControllerPath =
        "Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller";

    [MenuItem("Tools/Gardien Furtif/Player/05 - Configure Ch32 Player For WASD + Animations")]
    public static void ConfigureScenePlayer()
    {
        GameObject playerRoot = GameObject.Find(PlayerRootName);
        if (playerRoot == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "Could not find an active '" + PlayerRootName +
                "' object in the Hierarchy. No scene objects were changed.",
                "OK");
            return;
        }

        PlayerMovement movement = playerRoot.GetComponent<PlayerMovement>();
        CharacterController characterController = playerRoot.GetComponent<CharacterController>();
        Ch32PlayerAnimationBridge bridge = playerRoot.GetComponent<Ch32PlayerAnimationBridge>();

        Transform visualRoot = playerRoot.transform.Find(VisualRootName);
        if (visualRoot == null)
            visualRoot = playerRoot.GetComponentInChildren<Animator>(true)?.transform;

        Animator animator = visualRoot != null
            ? visualRoot.GetComponentInChildren<Animator>(true)
            : playerRoot.GetComponentInChildren<Animator>(true);

        AnimatorController connectedController =
            AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        if (movement == null || characterController == null || animator == null ||
            visualRoot == null || connectedController == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "The Ch32 Player is missing one or more required references:\n\n" +
                "PlayerMovement: " + (movement != null) + "\n" +
                "CharacterController: " + (characterController != null) + "\n" +
                "Ch32 Visual: " + (visualRoot != null) + "\n" +
                "Animator: " + (animator != null) + "\n" +
                "Connected Controller: " + (connectedController != null) + "\n\n" +
                "No scene objects were changed. Run the Animator build tool first if needed.",
                "OK");
            return;
        }

        // Validate every parameter consumed by Ch32PlayerAnimationBridge.
        // This prevents an older controller with only a partial parameter set
        // from silently passing scene setup and leaving the model without locomotion.
        string[] expectedParameters =
        {
            Ch32PlayerAnimationBridge.ParamSpeed,
            Ch32PlayerAnimationBridge.ParamRawSpeed,
            Ch32PlayerAnimationBridge.ParamMotionSpeed,
            Ch32PlayerAnimationBridge.ParamIsMoving,
            Ch32PlayerAnimationBridge.ParamIsSprinting,
            Ch32PlayerAnimationBridge.ParamIsCrouching,
            Ch32PlayerAnimationBridge.ParamIsGrounded,
            Ch32PlayerAnimationBridge.ParamIsCaptured,
            Ch32PlayerAnimationBridge.ParamTriggerCapture,
            Ch32PlayerAnimationBridge.ParamTriggerRelease,
            Ch32PlayerAnimationBridge.ParamTriggerGesture
        };
        string[] missingParameters = expectedParameters
            .Where(name => connectedController.parameters.All(p => p.name != name))
            .ToArray();

        if (missingParameters.Length > 0)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "The connected Animator Controller is missing parameters:\n" +
                string.Join(", ", missingParameters) +
                "\n\nRun '01 - Build Connected Ch32 Animator' again first.",
                "OK");
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            mainCamera = Object.FindFirstObjectByType<Camera>();

        if (mainCamera == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "No Camera was found in the active scene. No scene objects were changed.",
                "OK");
            return;
        }

        PlayerCameraController cameraController =
            mainCamera.GetComponent<PlayerCameraController>();

        if (cameraController == null)
            cameraController = Undo.AddComponent<PlayerCameraController>(mainCamera.gameObject);

        Avatar modelAvatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate != null && candidate.isHuman);

        if (modelAvatar == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "A Humanoid Avatar could not be found in " + ModelPath +
                ". Check the model Rig tab before continuing.",
                "OK");
            return;
        }

        if (bridge == null)
            bridge = Undo.AddComponent<Ch32PlayerAnimationBridge>(playerRoot);

        NoiseEmitter noiseEmitter = playerRoot.GetComponent<NoiseEmitter>();
        if (noiseEmitter == null)
            noiseEmitter = Undo.AddComponent<NoiseEmitter>(playerRoot);

        Undo.RecordObject(playerRoot, "Configure Ch32 Player");
        Undo.RecordObject(movement, "Configure Ch32 Player Movement");
        Undo.RecordObject(characterController, "Configure Ch32 Character Controller");
        Undo.RecordObject(animator, "Configure Ch32 Animator");
        Undo.RecordObject(bridge, "Configure Ch32 Animation Bridge");
        Undo.RecordObject(noiseEmitter, "Configure Ch32 Footstep Noise");
        Undo.RecordObject(cameraController, "Link Camera To Ch32 Player");

        animator.enabled = true;
        animator.avatar = modelAvatar;
        animator.runtimeAnimatorController = connectedController;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        SerializedObject movementObject = new SerializedObject(movement);
        SerializedProperty cameraTransformProperty = movementObject.FindProperty("cameraTransform");
        SerializedProperty cameraControllerProperty = movementObject.FindProperty("cameraController");
        SerializedProperty animationBridgeProperty = movementObject.FindProperty("animationBridge");

        if (cameraTransformProperty == null || cameraControllerProperty == null || animationBridgeProperty == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "PlayerMovement serialized references do not match the current script. No scene objects were changed.",
                "OK");
            return;
        }

        cameraTransformProperty.objectReferenceValue = mainCamera.transform;
        cameraControllerProperty.objectReferenceValue = cameraController;
        animationBridgeProperty.objectReferenceValue = bridge;
        movementObject.ApplyModifiedProperties();

        SerializedObject bridgeObject = new SerializedObject(bridge);
        SerializedProperty bridgeMovementProperty = bridgeObject.FindProperty("playerMovement");
        SerializedProperty bridgeAnimatorProperty = bridgeObject.FindProperty("targetAnimator");

        if (bridgeMovementProperty == null || bridgeAnimatorProperty == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Player Setup",
                "Ch32PlayerAnimationBridge serialized references do not match the current script. No scene objects were changed.",
                "OK");
            return;
        }

        bridgeMovementProperty.objectReferenceValue = movement;
        bridgeAnimatorProperty.objectReferenceValue = animator;
        bridgeObject.ApplyModifiedProperties();

        movement.SetCameraTransform(mainCamera.transform);
        bridge.ResolveReferences();
        bridge.ValidateAnimatorParameters();

        SerializedObject cameraObject = new SerializedObject(cameraController);
        cameraObject.FindProperty("target").objectReferenceValue = playerRoot.transform;
        cameraObject.FindProperty("playerMovement").objectReferenceValue = movement;
        cameraObject.FindProperty("visualRoot").objectReferenceValue = visualRoot;
        cameraObject.FindProperty("startInThirdPerson").boolValue = true;
        cameraObject.ApplyModifiedProperties();

        MissionManager missionManager = Object.FindFirstObjectByType<MissionManager>();
        if (missionManager != null)
        {
            Undo.RecordObject(missionManager, "Link Mission Manager To Ch32 Player");
            missionManager.player = playerRoot;
            PrefabUtility.RecordPrefabInstancePropertyModifications(missionManager);
            EditorUtility.SetDirty(missionManager);
        }

        GameObject legacyPlayer = GameObject.Find(LegacyPlayerName);
        bool legacyWasDisabled = false;
        if (legacyPlayer != null && legacyPlayer != playerRoot && legacyPlayer.activeSelf)
        {
            Undo.RecordObject(legacyPlayer, "Disable Legacy Player");
            legacyPlayer.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(legacyPlayer);
            legacyWasDisabled = true;
        }

        animator.Rebind();
        animator.Update(0f);

        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        PrefabUtility.RecordPrefabInstancePropertyModifications(movement);
        PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
        PrefabUtility.RecordPrefabInstancePropertyModifications(noiseEmitter);
        PrefabUtility.RecordPrefabInstancePropertyModifications(cameraController);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.SetDirty(playerRoot);
        EditorUtility.SetDirty(animator);
        EditorUtility.SetDirty(movement);
        EditorUtility.SetDirty(bridge);
        EditorUtility.SetDirty(noiseEmitter);
        EditorUtility.SetDirty(cameraController);

        EditorUtility.DisplayDialog(
            "Ch32 Player Setup Complete",
            "The Ch32 Player is configured for WASD + animation:\n\n" +
            "• Connected Animator Controller assigned\n" +
            "• Humanoid Avatar assigned\n" +
            "• PlayerMovement references repaired\n" +
            "• Animation Bridge references repaired\n" +
            "• Main Camera linked to Ch32_Player\n" +
            (missionManager != null ? "• Mission Manager linked to Ch32_Player\n" : string.Empty) +
            "• Root Motion disabled (CharacterController remains in charge)\n" +
            (legacyWasDisabled
                ? "• Old Player disabled (not deleted)\n"
                : "• No active legacy Player needed disabling\n") +
            "\nTest with WASD, Left Shift and Left Ctrl in Play Mode.",
            "OK");

        Debug.Log(
            "[Gardien Furtif] Ch32 Player scene setup complete. " +
            "WASD/animation bridge uses desired movement speed.");
    }
}
#endif
