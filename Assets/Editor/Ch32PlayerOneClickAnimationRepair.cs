#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-click repair for the Ch32 player animation pipeline.
/// Reimports the ten Mixamo clips, rebuilds the connected controller,
/// and rebinds the live scene player's Animator and animation bridge.
/// Does not modify player transforms, CharacterController dimensions,
/// doors, environment objects, or guard AI.
/// </summary>
public static class Ch32PlayerOneClickAnimationRepair
{
    private const string AnimationFolder = "Assets/Prefabs/Characters/animation";
    private const string ModelPath = "Assets/Prefabs/Characters/Player/Ch32_nonPBR.fbx";
    private const string ControllerPath = "Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller";
    private const string PlayerRootName = "Ch32_Player";
    private const string VisualRootName = "Ch32_Visual";

    private static readonly string[] AnimationFiles =
    {
        "Breathing Idle.fbx",
        "Walking.fbx",
        "Running.fbx",
        "Crouching.fbx",
        "Crouching Idle.fbx",
        "Crouched Walking.fbx",
        "Crouch To Stand.fbx",
        "Kneeling Down.fbx",
        "Kneeling Idle.fbx",
        "Hands Forward Gesture.fbx"
    };

    [MenuItem("Tools/Gardien Furtif/Player/06 - One-Click Repair Ch32 Animations + Ground Alignment", priority = 16)]
    public static void Repair()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Animation Repair",
                "Stop Play Mode first, then run this repair again.",
                "OK");
            return;
        }

        string[] missingFiles = AnimationFiles
            .Select(file => AnimationFolder + "/" + file)
            .Where(path => !System.IO.File.Exists(path))
            .ToArray();

        if (missingFiles.Length > 0)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Animation Repair",
                "These required animation files are missing:\n\n" +
                string.Join("\n", missingFiles) +
                "\n\nNo scene objects were changed.",
                "OK");
            return;
        }

        try
        {
            // Force Unity to reread the importer settings stored in the FBX .meta files.
            foreach (string file in AnimationFiles)
            {
                AssetDatabase.ImportAsset(
                    AnimationFolder + "/" + file,
                    ImportAssetOptions.ForceUpdate);
            }

            AssetDatabase.Refresh();

            // This checks all ten clips and rebuilds the connected 11-parameter controller.
            Ch32PlayerAnimatorSetup.BuildOrUpdateAnimatorController();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            AnimatorController controller =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

            if (!ValidateController(controller, out string controllerError))
            {
                EditorUtility.DisplayDialog(
                    "Ch32 Animation Repair",
                    "The connected Animator Controller did not pass validation:\n\n" +
                    controllerError +
                    "\n\nCheck the Console for the Animator Setup message.",
                    "OK");
                return;
            }

            GameObject playerRoot = GameObject.Find(PlayerRootName);
            if (playerRoot == null)
            {
                EditorUtility.DisplayDialog(
                    "Ch32 Animation Repair",
                    "The active scene does not contain '" + PlayerRootName +
                    "'. The Animator Controller was rebuilt, but no scene player was changed.",
                    "OK");
                return;
            }

            Transform visualRoot = playerRoot.transform.Find(VisualRootName);
            if (visualRoot == null)
                visualRoot = playerRoot.GetComponentInChildren<Animator>(true)?.transform;

            Animator animator = visualRoot != null
                ? visualRoot.GetComponentInChildren<Animator>(true)
                : playerRoot.GetComponentInChildren<Animator>(true);

            PlayerMovement movement = playerRoot.GetComponent<PlayerMovement>();
            Ch32PlayerAnimationBridge bridge =
                playerRoot.GetComponent<Ch32PlayerAnimationBridge>();

            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
                .OfType<Avatar>()
                .FirstOrDefault(candidate => candidate != null && candidate.isHuman);

            if (visualRoot == null || animator == null || movement == null ||
                bridge == null || avatar == null)
            {
                EditorUtility.DisplayDialog(
                    "Ch32 Animation Repair",
                    "Could not safely bind the scene player. Required references:\n\n" +
                    "Visual Root: " + (visualRoot != null) + "\n" +
                    "Animator: " + (animator != null) + "\n" +
                    "PlayerMovement: " + (movement != null) + "\n" +
                    "Animation Bridge: " + (bridge != null) + "\n" +
                    "Humanoid Avatar: " + (avatar != null) +
                    "\n\nNo player transform or collider values were changed.",
                    "OK");
                return;
            }

            Undo.RecordObject(animator, "Repair Ch32 Animator Binding");
            Undo.RecordObject(bridge, "Repair Ch32 Animation Bridge");
            Undo.RecordObject(movement, "Repair Ch32 Player Movement Animation Link");

            // Bind the exact controller and Avatar to the active scene character.
            animator.enabled = true;
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SerializedObject movementObject = new SerializedObject(movement);
            SerializedProperty bridgeProperty =
                movementObject.FindProperty("animationBridge");
            if (bridgeProperty == null)
                throw new InvalidOperationException(
                    "PlayerMovement.animationBridge serialized field was not found.");
            bridgeProperty.objectReferenceValue = bridge;
            movementObject.ApplyModifiedProperties();

            SerializedObject bridgeObject = new SerializedObject(bridge);
            SerializedProperty animatorProperty =
                bridgeObject.FindProperty("targetAnimator");
            SerializedProperty movementReferenceProperty =
                bridgeObject.FindProperty("playerMovement");

            if (animatorProperty == null || movementReferenceProperty == null)
                throw new InvalidOperationException(
                    "Ch32PlayerAnimationBridge serialized references were not found.");

            animatorProperty.objectReferenceValue = animator;
            movementReferenceProperty.objectReferenceValue = movement;
            bridgeObject.ApplyModifiedProperties();

            bridge.ResolveReferences();
            bridge.ValidateAnimatorParameters();

            if (!bridge.IsReady)
                throw new InvalidOperationException(
                    "The animation bridge could not validate the connected Animator parameters.");

            animator.Rebind();
            animator.Update(0f);

            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bridge);
            PrefabUtility.RecordPrefabInstancePropertyModifications(movement);

            EditorUtility.SetDirty(animator);
            EditorUtility.SetDirty(bridge);
            EditorUtility.SetDirty(movement);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            EditorUtility.DisplayDialog(
                "Ch32 Animation Repair Complete",
                "The Ch32 animation pipeline has been rebuilt and rebound:\n\n" +
                "• 10 Mixamo FBX files force-reimported\n" +
                "• Feet-based vertical root alignment reapplied\n" +
                "• Connected Animator Controller rebuilt and validated\n" +
                "• Humanoid Avatar rebound\n" +
                "• Animator Root Motion disabled\n" +
                "• Animation Bridge references repaired\n\n" +
                "Player position, CharacterController dimensions, doors and environment were left unchanged.\n\n" +
                "Save the scene with Ctrl+S, then test WASD, Shift and Ctrl.",
                "OK");

            Debug.Log(
                "[Ch32 Animation Repair] Complete. Controller='" +
                controller.name + "', Avatar='" + avatar.name +
                "'. Player transforms and CharacterController were not modified.",
                playerRoot);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "Ch32 Animation Repair Failed",
                exception.Message + "\n\nSee the Console for details.",
                "OK");
        }
    }

    private static bool ValidateController(
        AnimatorController controller,
        out string error)
    {
        if (controller == null)
        {
            error = "Controller asset not found: " + ControllerPath;
            return false;
        }

        string[] requiredNames =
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

        string[] missing = requiredNames
            .Where(name => controller.parameters.All(parameter => parameter.name != name))
            .ToArray();

        if (missing.Length > 0)
        {
            error = "Missing Animator parameters: " + string.Join(", ", missing);
            return false;
        }

        if (controller.layers == null || controller.layers.Length == 0)
        {
            error = "The controller has no Animator layers.";
            return false;
        }

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        string[] expectedStates =
        {
            "Standing Locomotion",
            "Crouching Enter",
            "Crouch Locomotion",
            "Crouch To Stand"
        };

        string[] availableStates = stateMachine.states
            .Select(item => item.state != null ? item.state.name : string.Empty)
            .ToArray();

        string[] missingStates = expectedStates
            .Where(name => !availableStates.Contains(name))
            .ToArray();

        if (missingStates.Length > 0)
        {
            error = "Missing connected locomotion states: " +
                    string.Join(", ", missingStates);
            return false;
        }

        if (stateMachine.defaultState == null || stateMachine.defaultState.motion == null)
        {
            error = "The default locomotion state has no animation motion.";
            return false;
        }

        error = null;
        return true;
    }
}
#endif
