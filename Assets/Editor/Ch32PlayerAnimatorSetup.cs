#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Editor utility that inspects the 10 Ch32 FBX animation files, validates Humanoid Avatar and
/// loop settings, and builds/updates AC_Ch32_Player_Connected.controller in-place so existing
/// GUIDs and prefab references remain intact.
/// </summary>
public static class Ch32PlayerAnimatorSetup
{
    public const string AnimationFolder = "Assets/Prefabs/Characters/animation";
    public const string ControllerPath = "Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller";
    public const string CharacterModelFbxPath = "Assets/Prefabs/Characters/Player/Ch32_nonPBR.fbx";
    public const string PlayerPrefabPath = "Assets/Prefabs/Characters/Player/Ch32_Player.prefab";

    // The 10 required animation FBX files
    private const string FbxBreathingIdle = "Breathing Idle.fbx";
    private const string FbxWalking = "Walking.fbx";
    private const string FbxRunning = "Running.fbx";
    private const string FbxCrouching = "Crouching.fbx";
    private const string FbxCrouchingIdle = "Crouching Idle.fbx";
    private const string FbxCrouchedWalking = "Crouched Walking.fbx";
    private const string FbxCrouchToStand = "Crouch To Stand.fbx";
    private const string FbxKneelingDown = "Kneeling Down.fbx";
    private const string FbxKneelingIdle = "Kneeling Idle.fbx";
    private const string FbxHandsForwardGesture = "Hands Forward Gesture.fbx";

    [MenuItem("Tools/Gardien Furtif/Player/01 - Build Connected Ch32 Animator", priority = 10)]
    public static void BuildOrUpdateAnimatorController()
    {
        EnsureDirectoryExists(Path.GetDirectoryName(ControllerPath));

        Avatar ch32Avatar = ResolveCh32Avatar();
        if (ch32Avatar == null || !ch32Avatar.isHuman)
        {
            const string message = "Could not find a valid Humanoid Avatar in " + CharacterModelFbxPath +
                                   ". Check Ch32_nonPBR.fbx > Rig > Animation Type = Humanoid.";
            Debug.LogError("[Ch32PlayerAnimatorSetup] " + message);
            EditorUtility.DisplayDialog("Ch32 Animator Setup", message, "OK");
            return;
        }

        // 1. Load and validate all 10 AnimationClips from their FBX containers
        AnimationClip clipBreathingIdle = LoadAndConfigureClip(FbxBreathingIdle, shouldLoop: true, ch32Avatar);
        AnimationClip clipWalking = LoadAndConfigureClip(FbxWalking, shouldLoop: true, ch32Avatar);
        AnimationClip clipRunning = LoadAndConfigureClip(FbxRunning, shouldLoop: true, ch32Avatar);

        AnimationClip clipCrouching = LoadAndConfigureClip(FbxCrouching, shouldLoop: false, ch32Avatar);
        AnimationClip clipCrouchingIdle = LoadAndConfigureClip(FbxCrouchingIdle, shouldLoop: true, ch32Avatar);
        AnimationClip clipCrouchedWalking = LoadAndConfigureClip(FbxCrouchedWalking, shouldLoop: true, ch32Avatar);
        AnimationClip clipCrouchToStand = LoadAndConfigureClip(FbxCrouchToStand, shouldLoop: false, ch32Avatar);

        AnimationClip clipKneelingDown = LoadAndConfigureClip(FbxKneelingDown, shouldLoop: false, ch32Avatar);
        AnimationClip clipKneelingIdle = LoadAndConfigureClip(FbxKneelingIdle, shouldLoop: true, ch32Avatar);

        AnimationClip clipHandsForwardGesture = LoadAndConfigureClip(FbxHandsForwardGesture, shouldLoop: false, ch32Avatar);

        AnimationClip[] requiredClips =
        {
            clipBreathingIdle, clipWalking, clipRunning,
            clipCrouching, clipCrouchingIdle, clipCrouchedWalking, clipCrouchToStand,
            clipKneelingDown, clipKneelingIdle, clipHandsForwardGesture
        };

        for (int i = 0; i < requiredClips.Length; i++)
        {
            if (requiredClips[i] == null)
            {
                const string message = "One or more required Ch32 animation clips could not be loaded. " +
                                       "Check the 10 FBX files in " + AnimationFolder +
                                       ". The existing Animator Controller was not changed.";
                Debug.LogError("[Ch32PlayerAnimatorSetup] " + message);
                EditorUtility.DisplayDialog("Ch32 Animator Setup", message, "OK");
                return;
            }
        }

        // 2. Load existing controller to preserve GUID, or create if missing
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }
        else
        {
            ClearExistingControllerContents(controller);
        }

        // 3. Add all Animator parameters required by Ch32PlayerAnimationBridge
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamRawSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamMotionSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamIsMoving, AnimatorControllerParameterType.Bool);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamIsSprinting, AnimatorControllerParameterType.Bool);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamIsCrouching, AnimatorControllerParameterType.Bool);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamIsGrounded, AnimatorControllerParameterType.Bool);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamIsCaptured, AnimatorControllerParameterType.Bool);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamTriggerCapture, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamTriggerRelease, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(Ch32PlayerAnimationBridge.ParamTriggerGesture, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine rootSm = controller.layers[0].stateMachine;
        rootSm.name = "Base Layer";

        // 4. Create Standing Locomotion Blend Tree (Clips 1, 2, 3: Breathing Idle, Walking, Running)
        BlendTree standingTree;
        AnimatorState stateStandingLocomotion = controller.CreateBlendTreeInController(
            "Standing Locomotion",
            out standingTree,
            0
        );
        SetStatePosition(rootSm, stateStandingLocomotion, new Vector3(300f, 120f, 0f));
        standingTree.name = "Standing Locomotion BlendTree";
        standingTree.blendType = BlendTreeType.Simple1D;
        standingTree.blendParameter = Ch32PlayerAnimationBridge.ParamSpeed;
        standingTree.useAutomaticThresholds = false;
        standingTree.AddChild(clipBreathingIdle, 0.0f);
        standingTree.AddChild(clipWalking, 0.5f);
        standingTree.AddChild(clipRunning, 1.0f);

        rootSm.defaultState = stateStandingLocomotion;

        // 5. Create Crouch States (Clips 4, 5, 6, 7: Crouching, Crouching Idle, Crouched Walking, Crouch To Stand)
        AnimatorState stateCrouchEnter = rootSm.AddState("Crouching Enter", new Vector3(580f, 20f, 0f));
        stateCrouchEnter.motion = clipCrouching;
        stateCrouchEnter.speed = 1.25f;

        BlendTree crouchTree;
        AnimatorState stateCrouchLocomotion = controller.CreateBlendTreeInController(
            "Crouch Locomotion",
            out crouchTree,
            0
        );
        SetStatePosition(rootSm, stateCrouchLocomotion, new Vector3(840f, 120f, 0f));
        crouchTree.name = "Crouch Locomotion BlendTree";
        crouchTree.blendType = BlendTreeType.Simple1D;
        crouchTree.blendParameter = Ch32PlayerAnimationBridge.ParamSpeed;
        crouchTree.useAutomaticThresholds = false;
        crouchTree.AddChild(clipCrouchingIdle, 0.0f);
        crouchTree.AddChild(clipCrouchedWalking, 0.5f);

        AnimatorState stateCrouchExit = rootSm.AddState("Crouch To Stand", new Vector3(580f, 220f, 0f));
        stateCrouchExit.motion = clipCrouchToStand;
        stateCrouchExit.speed = 1.25f;

        // 6. Create Captured / Kneeling States (Clips 8, 9: Kneeling Down, Kneeling Idle)
        AnimatorState stateKneelingDown = rootSm.AddState("Kneeling Down", new Vector3(300f, -140f, 0f));
        stateKneelingDown.motion = clipKneelingDown;
        stateKneelingDown.speed = 1.0f;

        AnimatorState stateKneelingIdle = rootSm.AddState("Kneeling Idle", new Vector3(580f, -140f, 0f));
        stateKneelingIdle.motion = clipKneelingIdle;
        stateKneelingIdle.speed = 1.0f;

        // 7. Create Hands Forward Gesture State (Clip 10: Hands Forward Gesture)
        AnimatorState stateHandsForwardGesture = rootSm.AddState("Hands Forward Gesture", new Vector3(300f, 310f, 0f));
        stateHandsForwardGesture.motion = clipHandsForwardGesture;
        stateHandsForwardGesture.speed = 1.0f;

        // 8. Wire Crouch Transitions
        // Standing -> Crouch Enter
        AnimatorStateTransition toCrouchEnter = stateStandingLocomotion.AddTransition(stateCrouchEnter);
        toCrouchEnter.hasExitTime = false;
        toCrouchEnter.duration = 0.14f;
        toCrouchEnter.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // Crouch Enter -> Crouch Locomotion (on clip completion)
        AnimatorStateTransition enterToCrouchLoco = stateCrouchEnter.AddTransition(stateCrouchLocomotion);
        enterToCrouchLoco.hasExitTime = true;
        enterToCrouchLoco.exitTime = 0.82f;
        enterToCrouchLoco.duration = 0.15f;

        // Crouch Enter -> Crouch Locomotion (immediate blend if player is actively moving in crouch)
        AnimatorStateTransition enterToCrouchMoving = stateCrouchEnter.AddTransition(stateCrouchLocomotion);
        enterToCrouchMoving.hasExitTime = true;
        enterToCrouchMoving.exitTime = 0.35f;
        enterToCrouchMoving.duration = 0.18f;
        enterToCrouchMoving.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsMoving);

        // Crouch Enter -> Crouch Exit (if player releases crouch early)
        AnimatorStateTransition enterAbortToStand = stateCrouchEnter.AddTransition(stateCrouchExit);
        enterAbortToStand.hasExitTime = false;
        enterAbortToStand.duration = 0.15f;
        enterAbortToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // Crouch Locomotion -> Crouch Exit
        AnimatorStateTransition crouchToExit = stateCrouchLocomotion.AddTransition(stateCrouchExit);
        crouchToExit.hasExitTime = false;
        crouchToExit.duration = 0.14f;
        crouchToExit.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // Crouch Exit -> Standing Locomotion (on clip completion)
        AnimatorStateTransition exitToStanding = stateCrouchExit.AddTransition(stateStandingLocomotion);
        exitToStanding.hasExitTime = true;
        exitToStanding.exitTime = 0.85f;
        exitToStanding.duration = 0.15f;

        // Crouch Exit -> Standing Locomotion (responsive early blend if player moves while standing up)
        AnimatorStateTransition exitToStandingMoving = stateCrouchExit.AddTransition(stateStandingLocomotion);
        exitToStandingMoving.hasExitTime = true;
        exitToStandingMoving.exitTime = 0.45f;
        exitToStandingMoving.duration = 0.18f;
        exitToStandingMoving.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsMoving);
        exitToStandingMoving.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // Crouch Exit -> Crouch Enter (if player presses crouch again before finishing stand-up)
        AnimatorStateTransition exitBackToCrouch = stateCrouchExit.AddTransition(stateCrouchEnter);
        exitBackToCrouch.hasExitTime = false;
        exitBackToCrouch.duration = 0.15f;
        exitBackToCrouch.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // 9. Wire Captured (Kneeling Down -> Kneeling Idle) Transitions
        AnimatorStateTransition anyToKneeling = rootSm.AddAnyStateTransition(stateKneelingDown);
        anyToKneeling.hasExitTime = false;
        anyToKneeling.duration = 0.18f;
        anyToKneeling.canTransitionToSelf = false;
        anyToKneeling.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamTriggerCapture);

        // Fallback direct transition from Standing/Crouch if IsCaptured bool is set directly
        AnimatorStateTransition standingToKneeling = stateStandingLocomotion.AddTransition(stateKneelingDown);
        standingToKneeling.hasExitTime = false;
        standingToKneeling.duration = 0.18f;
        standingToKneeling.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);

        AnimatorStateTransition crouchToKneeling = stateCrouchLocomotion.AddTransition(stateKneelingDown);
        crouchToKneeling.hasExitTime = false;
        crouchToKneeling.duration = 0.18f;
        crouchToKneeling.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);

        // Kneeling Down -> Kneeling Idle
        AnimatorStateTransition kneelingDownToIdle = stateKneelingDown.AddTransition(stateKneelingIdle);
        kneelingDownToIdle.hasExitTime = true;
        kneelingDownToIdle.exitTime = 0.88f;
        kneelingDownToIdle.duration = 0.16f;

        // Release from Kneeling Idle / Down -> Standing or Crouch Locomotion
        AnimatorStateTransition kneelingIdleToStand = stateKneelingIdle.AddTransition(stateStandingLocomotion);
        kneelingIdleToStand.hasExitTime = false;
        kneelingIdleToStand.duration = 0.25f;
        kneelingIdleToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);
        kneelingIdleToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        AnimatorStateTransition kneelingIdleToCrouch = stateKneelingIdle.AddTransition(stateCrouchLocomotion);
        kneelingIdleToCrouch.hasExitTime = false;
        kneelingIdleToCrouch.duration = 0.25f;
        kneelingIdleToCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);
        kneelingIdleToCrouch.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        AnimatorStateTransition kneelingDownToStand = stateKneelingDown.AddTransition(stateStandingLocomotion);
        kneelingDownToStand.hasExitTime = false;
        kneelingDownToStand.duration = 0.22f;
        kneelingDownToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);

        // 10. Wire Hands Forward Gesture Transitions (One-shot -> returns to active Standing or Crouch locomotion)
        AnimatorStateTransition standingToGesture = stateStandingLocomotion.AddTransition(stateHandsForwardGesture);
        standingToGesture.hasExitTime = false;
        standingToGesture.duration = 0.15f;
        standingToGesture.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamTriggerGesture);
        standingToGesture.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);

        AnimatorStateTransition crouchToGesture = stateCrouchLocomotion.AddTransition(stateHandsForwardGesture);
        crouchToGesture.hasExitTime = false;
        crouchToGesture.duration = 0.18f;
        crouchToGesture.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamTriggerGesture);
        crouchToGesture.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCaptured);

        // Return from Hands Forward Gesture to Standing Locomotion
        AnimatorStateTransition gestureToStanding = stateHandsForwardGesture.AddTransition(stateStandingLocomotion);
        gestureToStanding.hasExitTime = true;
        gestureToStanding.exitTime = 0.88f;
        gestureToStanding.duration = 0.20f;
        gestureToStanding.AddCondition(AnimatorConditionMode.IfNot, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        // Return from Hands Forward Gesture to Crouch Locomotion if crouched
        AnimatorStateTransition gestureToCrouch = stateHandsForwardGesture.AddTransition(stateCrouchLocomotion);
        gestureToCrouch.hasExitTime = true;
        gestureToCrouch.exitTime = 0.88f;
        gestureToCrouch.duration = 0.20f;
        gestureToCrouch.AddCondition(AnimatorConditionMode.If, 0f, Ch32PlayerAnimationBridge.ParamIsCrouching);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        SyncPlayerPrefabReferences(controller, ch32Avatar);

        Debug.Log($"[Ch32PlayerAnimatorSetup] Successfully built '{ControllerPath}' with all 10 Ch32 animations.");
    }

    private static void SetStatePosition(AnimatorStateMachine stateMachine, AnimatorState targetState, Vector3 position)
    {
        ChildAnimatorState[] childStates = stateMachine.states;
        for (int i = 0; i < childStates.Length; i++)
        {
            if (childStates[i].state == targetState)
            {
                childStates[i].position = position;
                stateMachine.states = childStates;
                return;
            }
        }
    }

    private static void ClearExistingControllerContents(AnimatorController controller)
    {
        // Remove sub-asset BlendTrees from the controller asset before rebuilding
        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(ControllerPath);
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is BlendTree bt)
            {
                UnityEngine.Object.DestroyImmediate(bt, true);
            }
        }

        if (controller.layers.Length > 0)
        {
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            ChildAnimatorState[] states = sm.states;
            for (int i = states.Length - 1; i >= 0; i--)
            {
                sm.RemoveState(states[i].state);
            }

            AnimatorStateTransition[] anyTransitions = sm.anyStateTransitions;
            for (int i = anyTransitions.Length - 1; i >= 0; i--)
            {
                sm.RemoveAnyStateTransition(anyTransitions[i]);
            }
        }

        AnimatorControllerParameter[] parameters = controller.parameters;
        for (int i = parameters.Length - 1; i >= 0; i--)
        {
            controller.RemoveParameter(parameters[i]);
        }
    }

    private static Avatar ResolveCh32Avatar()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(CharacterModelFbxPath);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Avatar avatar && avatar.isHuman)
            {
                return avatar;
            }
        }

        string[] guids = AssetDatabase.FindAssets("Ch32_nonPBR t:Model");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int j = 0; j < assets.Length; j++)
            {
                if (assets[j] is Avatar avatar && avatar.isHuman)
                {
                    return avatar;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Inspects all sub-assets inside the FBX file (handling Mixamo's "mixamo.com" internal clip naming)
    /// and configures loopTime and root pose baking on the ModelImporter.
    /// </summary>
    private static AnimationClip LoadAndConfigureClip(string fbxFileName, bool shouldLoop, Avatar referenceAvatar)
    {
        string fullPath = $"{AnimationFolder}/{fbxFileName}";
        if (!File.Exists(fullPath))
        {
            string searchName = Path.GetFileNameWithoutExtension(fbxFileName);
            string[] guids = AssetDatabase.FindAssets($"{searchName} t:Model", new[] { AnimationFolder });
            if (guids.Length > 0)
            {
                fullPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            }
        }

        if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
        {
            Debug.LogError($"[Ch32PlayerAnimatorSetup] Animation FBX not found: {fbxFileName}");
            return null;
        }

        ModelImporter importer = AssetImporter.GetAtPath(fullPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"[Ch32PlayerAnimatorSetup] No ModelImporter found for '{fullPath}'.");
            return null;
        }

        bool importerChanged = false;

        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importerChanged = true;
        }

        if (referenceAvatar != null)
        {
            if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importerChanged = true;
            }

            if (importer.sourceAvatar != referenceAvatar)
            {
                importer.sourceAvatar = referenceAvatar;
                importerChanged = true;
            }
        }

        ModelImporterClipAnimation[] clipAnimations = importer.clipAnimations;
        if (clipAnimations == null || clipAnimations.Length == 0)
        {
            clipAnimations = importer.defaultClipAnimations;
        }

        if (clipAnimations == null || clipAnimations.Length == 0)
        {
            Debug.LogError($"[Ch32PlayerAnimatorSetup] No clip definitions found in '{fullPath}'.");
            return null;
        }

        for (int i = 0; i < clipAnimations.Length; i++)
        {
            if (clipAnimations[i].loopTime != shouldLoop ||
                clipAnimations[i].loopPose != shouldLoop ||
                !clipAnimations[i].lockRootHeightY ||
                !clipAnimations[i].lockRootRotation ||
                clipAnimations[i].lockRootPositionXZ ||
                !clipAnimations[i].keepOriginalOrientation ||
                clipAnimations[i].keepOriginalPositionY ||
                !clipAnimations[i].keepOriginalPositionXZ ||
                !clipAnimations[i].heightFromFeet ||
                !Mathf.Approximately(clipAnimations[i].heightOffset, 0f))
            {
                clipAnimations[i].loopTime = shouldLoop;
                clipAnimations[i].loopPose = shouldLoop;
                clipAnimations[i].lockRootRotation = true;
                clipAnimations[i].lockRootHeightY = true;
                clipAnimations[i].lockRootPositionXZ = false;
                clipAnimations[i].keepOriginalOrientation = true;

                // Use the character's feet as the vertical root reference.
                // Keeping the source FBX's original Y offset can make a correctly
                // positioned Humanoid model appear sunk into the ground.
                clipAnimations[i].keepOriginalPositionY = false;
                clipAnimations[i].heightFromFeet = true;
                clipAnimations[i].heightOffset = 0f;

                clipAnimations[i].keepOriginalPositionXZ = true;
                importerChanged = true;
            }
        }

        if (importerChanged)
        {
            importer.clipAnimations = clipAnimations;
            importer.SaveAndReimport();
        }

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fullPath);
        AnimationClip resolvedClip = null;

        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                resolvedClip = clip;
                break;
            }
        }

        if (resolvedClip == null)
        {
            Debug.LogError($"[Ch32PlayerAnimatorSetup] Could not find a valid AnimationClip inside '{fullPath}'.");
        }

        return resolvedClip;
    }

    private static void SyncPlayerPrefabReferences(AnimatorController controller, Avatar ch32Avatar)
    {
        GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (prefabRoot == null)
        {
            return;
        }

        using (PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(PlayerPrefabPath))
        {
            GameObject root = scope.prefabContentsRoot;

            CharacterController cc = root.GetComponent<CharacterController>();
            if (cc == null)
            {
                cc = root.AddComponent<CharacterController>();
            }

            cc.height = 1.75f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.radius = 0.26f;
            cc.stepOffset = 0.30f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.06f;

            PlayerMovement movement = root.GetComponent<PlayerMovement>();
            if (movement == null)
            {
                movement = root.AddComponent<PlayerMovement>();
            }

            Ch32PlayerAnimationBridge bridge = root.GetComponent<Ch32PlayerAnimationBridge>();
            if (bridge == null)
            {
                bridge = root.AddComponent<Ch32PlayerAnimationBridge>();
            }

            Animator animator = root.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (ch32Avatar != null)
                {
                    animator.avatar = ch32Avatar;
                }
            }

            SerializedObject movementObject = new SerializedObject(movement);
            SetObjectReference(movementObject, "animationBridge", bridge);
            SetFloat(movementObject, "standingHeight", cc.height);
            SetVector3(movementObject, "standingCenter", cc.center);
            SetFloat(movementObject, "capsuleRadius", cc.radius);
            movementObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject bridgeObject = new SerializedObject(bridge);
            SetObjectReference(bridgeObject, "playerMovement", movement);
            SetObjectReference(bridgeObject, "targetAnimator", animator);
            bridgeObject.ApplyModifiedPropertiesWithoutUndo();

            bridge.ResolveReferences();
            bridge.ValidateAnimatorParameters();

            // The old Player prefab emits footstep noise for guard hearing; keep that on Ch32 too.
            if (root.GetComponent<NoiseEmitter>() == null)
            {
                root.AddComponent<NoiseEmitter>();
            }

            EditorUtility.SetDirty(movement);
            EditorUtility.SetDirty(bridge);
            EditorUtility.SetDirty(root);
        }
    }

    private static void SetObjectReference(SerializedObject serializedObject, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            Debug.LogWarning("[Ch32PlayerAnimatorSetup] Serialized field not found: " + propertyName);
            return;
        }

        property.objectReferenceValue = value;
    }

    private static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            Debug.LogWarning("[Ch32PlayerAnimatorSetup] Serialized field not found: " + propertyName);
            return;
        }

        property.floatValue = value;
    }

    private static void SetVector3(SerializedObject serializedObject, string propertyName, Vector3 value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            Debug.LogWarning("[Ch32PlayerAnimatorSetup] Serialized field not found: " + propertyName);
            return;
        }

        property.vector3Value = value;
    }

    private static void EnsureDirectoryExists(string assetDirectory)
    {
        if (!string.IsNullOrEmpty(assetDirectory) && !Directory.Exists(assetDirectory))
        {
            Directory.CreateDirectory(assetDirectory);
        }
    }
}
#endif