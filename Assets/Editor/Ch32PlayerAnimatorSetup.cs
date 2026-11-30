#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds a clean, reusable Animator Controller for the Ch32 Mixamo character.
/// The original AC_Ch32_Player.controller is preserved.
/// </summary>
public static class Ch32PlayerAnimatorSetup
{
    private const string OutputControllerPath =
        "Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller";

    private const string AnimationFolder = "Assets/Prefabs/Characters/animation/";

    private const string IdlePath = AnimationFolder + "Breathing Idle.fbx";
    private const string WalkPath = AnimationFolder + "Walking.fbx";
    private const string RunPath = AnimationFolder + "Running.fbx";
    private const string CrouchIdlePath = AnimationFolder + "Crouching Idle.fbx";
    private const string CrouchWalkPath = AnimationFolder + "Crouched Walking.fbx";
    private const string CrouchDownPath = AnimationFolder + "Crouching.fbx";
    private const string StandUpPath = AnimationFolder + "Crouch To Stand.fbx";
    private const string KneelDownPath = AnimationFolder + "Kneeling Down.fbx";
    private const string KneelIdlePath = AnimationFolder + "Kneeling Idle.fbx";

    private const string SpeedParameter = "Speed";
    private const string CrouchParameter = "IsCrouching";
    private const string CapturedParameter = "IsCaptured";
    private const string CaptureTrigger = "Capture";

    [MenuItem("Tools/Gardien Furtif/Player/01 - Build Connected Ch32 Animator")]
    public static void BuildConnectedAnimator()
    {
        string[] requiredPaths =
        {
            IdlePath, WalkPath, RunPath,
            CrouchIdlePath, CrouchWalkPath,
            CrouchDownPath, StandUpPath,
            KneelDownPath, KneelIdlePath
        };

        string[] missing = requiredPaths
            .Where(path => AssetDatabase.LoadMainAssetAtPath(path) == null)
            .ToArray();

        if (missing.Length > 0)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Animator Setup",
                "The following animation FBX files are missing:\n\n" +
                string.Join("\n", missing) +
                "\n\nNo controller was changed.",
                "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(OutputControllerPath) != null)
        {
            bool rebuild = EditorUtility.DisplayDialog(
                "Rebuild Connected Ch32 Animator",
                "A generated connected controller already exists. Replace only that generated controller? " +
                "The original AC_Ch32_Player.controller and all FBX files will remain untouched.",
                "Rebuild Connected Controller",
                "Cancel");

            if (!rebuild)
                return;

            AssetDatabase.DeleteAsset(OutputControllerPath);
        }

        // Enforce loop settings consistently before reading the animation clips.
        SetLoopTime(IdlePath, true);
        SetLoopTime(WalkPath, true);
        SetLoopTime(RunPath, true);
        SetLoopTime(CrouchIdlePath, true);
        SetLoopTime(CrouchWalkPath, true);
        SetLoopTime(CrouchDownPath, false);
        SetLoopTime(StandUpPath, false);
        SetLoopTime(KneelDownPath, false);
        SetLoopTime(KneelIdlePath, true);

        AssetDatabase.Refresh();

        AnimationClip idle = LoadClip(IdlePath);
        AnimationClip walk = LoadClip(WalkPath);
        AnimationClip run = LoadClip(RunPath);
        AnimationClip crouchIdle = LoadClip(CrouchIdlePath);
        AnimationClip crouchWalk = LoadClip(CrouchWalkPath);
        AnimationClip crouchDown = LoadClip(CrouchDownPath);
        AnimationClip standUp = LoadClip(StandUpPath);
        AnimationClip kneelDown = LoadClip(KneelDownPath);
        AnimationClip kneelIdle = LoadClip(KneelIdlePath);

        AnimationClip[] clips =
        {
            idle, walk, run, crouchIdle, crouchWalk,
            crouchDown, standUp, kneelDown, kneelIdle
        };

        if (clips.Any(clip => clip == null))
        {
            EditorUtility.DisplayDialog(
                "Ch32 Animator Setup",
                "Unity could not read one or more Animation Clips from the FBX files. " +
                "Check that each FBX has Animation Import enabled. No controller was created.",
                "OK");
            return;
        }

        AnimatorController controller =
            AnimatorController.CreateAnimatorControllerAtPath(OutputControllerPath);

        if (controller == null)
        {
            EditorUtility.DisplayDialog(
                "Ch32 Animator Setup",
                "Unity could not create the connected Animator Controller.",
                "OK");
            return;
        }

        controller.AddParameter(SpeedParameter, AnimatorControllerParameterType.Float);
        controller.AddParameter(CrouchParameter, AnimatorControllerParameterType.Bool);
        controller.AddParameter(CapturedParameter, AnimatorControllerParameterType.Bool);
        controller.AddParameter(CaptureTrigger, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        // Remove the empty default state that Unity may create with a new controller.
        foreach (ChildAnimatorState child in machine.states)
            machine.RemoveState(child.state);

        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            machine.RemoveAnyStateTransition(transition);

        BlendTree normalTree = CreateBlendTree(
            controller,
            "BT_Locomotion",
            new[]
            {
                new ChildMotion { motion = idle, threshold = 0f },
                new ChildMotion { motion = walk, threshold = 3.2f },
                new ChildMotion { motion = run, threshold = 5.2f }
            });

        BlendTree crouchTree = CreateBlendTree(
            controller,
            "BT_Crouch_Locomotion",
            new[]
            {
                new ChildMotion { motion = crouchIdle, threshold = 0f },
                new ChildMotion { motion = crouchWalk, threshold = 1.65f }
            });

        AnimatorState locomotion = machine.AddState(
            "Locomotion - Idle Walk Run", new Vector3(280f, 80f, 0f));
        locomotion.motion = normalTree;

        AnimatorState crouchStart = machine.AddState(
            "Crouch Down", new Vector3(560f, 230f, 0f));
        crouchStart.motion = crouchDown;

        AnimatorState crouchLocomotion = machine.AddState(
            "Crouched - Idle Walk", new Vector3(840f, 230f, 0f));
        crouchLocomotion.motion = crouchTree;

        AnimatorState standUpState = machine.AddState(
            "Crouch To Stand", new Vector3(560f, 80f, 0f));
        standUpState.motion = standUp;

        AnimatorState kneelingDown = machine.AddState(
            "Captured - Kneeling Down", new Vector3(560f, 450f, 0f));
        kneelingDown.motion = kneelDown;

        AnimatorState kneelingIdle = machine.AddState(
            "Captured - Kneeling Idle", new Vector3(840f, 450f, 0f));
        kneelingIdle.motion = kneelIdle;

        machine.defaultState = locomotion;

        AddConditionTransition(
            locomotion, crouchStart,
            AnimatorConditionMode.If, CrouchParameter, 0.12f);

        AddExitTimeTransition(crouchStart, crouchLocomotion, 0.95f, 0.10f);

        AddConditionTransition(
            crouchLocomotion, standUpState,
            AnimatorConditionMode.IfNot, CrouchParameter, 0.12f);

        AddExitTimeTransition(standUpState, locomotion, 0.95f, 0.10f);

        AnimatorStateTransition captureTransition =
            machine.AddAnyStateTransition(kneelingDown);
        captureTransition.hasExitTime = false;
        captureTransition.hasFixedDuration = true;
        captureTransition.duration = 0.08f;
        captureTransition.canTransitionToSelf = false;
        captureTransition.AddCondition(
            AnimatorConditionMode.If, 0f, CaptureTrigger);

        AddExitTimeTransition(kneelingDown, kneelingIdle, 0.95f, 0.10f);

        AddConditionTransition(
            kneelingIdle, locomotion,
            AnimatorConditionMode.IfNot, CapturedParameter, 0.15f);

        machine.anyStatePosition = new Vector3(80f, 450f, 0f);
        machine.entryPosition = new Vector3(80f, 80f, 0f);
        machine.exitPosition = new Vector3(1120f, 80f, 0f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Ch32 Animator Setup",
            "Connected Animator Controller created successfully:\n\n" +
            OutputControllerPath +
            "\n\nParameters: Speed, IsCrouching, IsCaptured, Capture" +
            "\nNormal movement and crouched movement use 1D Blend Trees." +
            "\nCapture uses Kneeling Down followed by Kneeling Idle." +
            "\n\nThe original controller and source FBX files were preserved.",
            "OK");

        Debug.Log("[Gardien Furtif] Connected Ch32 Animator created at " + OutputControllerPath);
    }

    [MenuItem("Tools/Gardien Furtif/Player/02 - Assign Connected Animator To Selected Player")]
    public static void AssignConnectedAnimatorToSelectedPlayer()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog(
                "Assign Ch32 Animator",
                "Select the Player root or the Ch32 character object in the Hierarchy first.",
                "OK");
            return;
        }

        AnimatorController controller =
            AssetDatabase.LoadAssetAtPath<AnimatorController>(OutputControllerPath);

        if (controller == null)
        {
            EditorUtility.DisplayDialog(
                "Assign Ch32 Animator",
                "The connected controller has not been generated yet. Run menu item 01 first.",
                "OK");
            return;
        }

        Animator animator = selected.GetComponent<Animator>();
        if (animator == null)
            animator = selected.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            EditorUtility.DisplayDialog(
                "Assign Ch32 Animator",
                "No Animator component was found on the selected object or its children.",
                "OK");
            return;
        }

        Undo.RecordObject(animator, "Assign Connected Ch32 Animator");
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        EditorUtility.SetDirty(animator);

        PlayerMovement movement = selected.GetComponent<PlayerMovement>();
        if (movement == null)
            movement = selected.GetComponentInParent<PlayerMovement>();

        string message =
            "The connected Animator Controller was assigned to:\n" +
            animator.gameObject.name +
            "\n\nApply Root Motion is disabled so CharacterController movement remains in control.";

        if (movement != null)
        {
            Ch32PlayerAnimationBridge bridge =
                movement.GetComponent<Ch32PlayerAnimationBridge>();

            if (bridge == null)
                bridge = Undo.AddComponent<Ch32PlayerAnimationBridge>(movement.gameObject);

            SerializedObject serializedBridge = new SerializedObject(bridge);
            serializedBridge.FindProperty("movement").objectReferenceValue = movement;
            serializedBridge.FindProperty("animator").objectReferenceValue = animator;
            serializedBridge.ApplyModifiedProperties();

            message += "\n\nCh32PlayerAnimationBridge was also added to the Player root.";
        }
        else
        {
            message +=
                "\n\nNo PlayerMovement component was found. The controller is assigned, " +
                "but automatic movement parameters will work only after the bridge is added " +
                "to a Player root that has PlayerMovement.";
        }

        EditorUtility.DisplayDialog("Assign Ch32 Animator", message, "OK");
    }

    private static void SetLoopTime(string assetPath, bool loop)
    {
        ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer == null)
            throw new InvalidOperationException("Could not access ModelImporter for " + assetPath);

        ModelImporterClipAnimation[] clipSettings = importer.clipAnimations;
        if (clipSettings == null || clipSettings.Length == 0)
            clipSettings = importer.defaultClipAnimations;

        if (clipSettings == null || clipSettings.Length == 0)
            throw new InvalidOperationException("No animation clip settings found in " + assetPath);

        bool changed = false;
        for (int i = 0; i < clipSettings.Length; i++)
        {
            if (clipSettings[i].loopTime != loop)
            {
                clipSettings[i].loopTime = loop;
                changed = true;
            }

            if (clipSettings[i].loopPose != loop)
            {
                clipSettings[i].loopPose = loop;
                changed = true;
            }
        }

        if (changed)
        {
            importer.clipAnimations = clipSettings;
            importer.SaveAndReimport();
        }
    }

    private static AnimationClip LoadClip(string assetPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(assetPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(clip => clip != null && !clip.name.StartsWith("__"));
    }

    private static BlendTree CreateBlendTree(
        AnimatorController controller,
        string treeName,
        ChildMotion[] children)
    {
        BlendTree tree = new BlendTree
        {
            name = treeName,
            blendType = BlendTreeType.Simple1D,
            blendParameter = SpeedParameter,
            useAutomaticThresholds = false
        };

        AssetDatabase.AddObjectToAsset(tree, controller);

        foreach (ChildMotion child in children)
            tree.AddChild(child.motion, child.threshold);

        EditorUtility.SetDirty(tree);
        return tree;
    }

    private static void AddConditionTransition(
        AnimatorState from,
        AnimatorState to,
        AnimatorConditionMode condition,
        string parameter,
        float duration)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.AddCondition(condition, 0f, parameter);
    }

    private static void AddExitTimeTransition(
        AnimatorState from,
        AnimatorState to,
        float exitTime,
        float duration)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = true;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.duration = duration;
    }
}
#endif
