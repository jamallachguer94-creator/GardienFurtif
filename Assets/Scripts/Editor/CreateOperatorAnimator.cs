using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class CreateOperatorAnimator
{
    private const string AnimFolder = "Assets/Models/Operator/Animations/";
    private const string ControllerPath = "Assets/Models/Operator/OperatorAnimator.controller";

    [MenuItem("Gardien Furtif/Create Operator Animator")]
    public static void Create()
    {
        AnimationClip idle = LoadClip("Standing Idle.fbx");
        AnimationClip walk = LoadClip("Female Walk.fbx");
        AnimationClip work = LoadClip("Look Around.fbx");
        AnimationClip alarmed = LoadClip("Terrified.fbx");

        if (idle == null || walk == null || work == null || alarmed == null)
        {
            Debug.LogError("[OperatorAnimator] a clip was not found, check the file names in " + AnimFolder);
            return;
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Working", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Alarmed", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        AnimatorState walkState = sm.AddState("Walk");
        AnimatorState workState = sm.AddState("Work");
        AnimatorState alarmedState = sm.AddState("Alarmed");
        idleState.motion = idle;
        walkState.motion = walk;
        workState.motion = work;
        alarmedState.motion = alarmed;
        sm.defaultState = idleState;

        AddSpeed(idleState, walkState, AnimatorConditionMode.Greater);
        AddSpeed(walkState, idleState, AnimatorConditionMode.Less);
        AddBool(idleState, workState, "Working", true);
        AddBool(workState, idleState, "Working", false);
        AddBool(alarmedState, idleState, "Alarmed", false);

        AnimatorStateTransition any = sm.AddAnyStateTransition(alarmedState);
        any.hasExitTime = false;
        any.duration = 0.2f;
        any.canTransitionToSelf = false;
        any.AddCondition(AnimatorConditionMode.If, 0, "Alarmed");

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("[OperatorAnimator] controller created at " + ControllerPath);
    }

    private static AnimationClip LoadClip(string file)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(AnimFolder + file))
        {
            if (o is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
        }
        return null;
    }

    private static void AddSpeed(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(mode, 0.1f, "Speed");
    }

    private static void AddBool(AnimatorState from, AnimatorState to, string param, bool value)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0, param);
    }
}