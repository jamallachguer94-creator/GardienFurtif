using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu: Gardien Furtif > Create Guard Animator
// Builds Assets/Models/The_guards/GuardAnimator.controller from the 5 guard clips.
public static class CreateGuardAnimator
{
    private const string AnimFolder = "Assets/Models/The_guards/Animations/";
    private const string ControllerPath = "Assets/Models/The_guards/GuardAnimator.controller";

    [MenuItem("Gardien Furtif/Create Guard Animator")]
    public static void Create()
    {
        AnimationClip idle = LoadClip("Breathing Idle");
        AnimationClip walk = LoadClip("Walking");
        AnimationClip run = LoadClip("Running");
        AnimationClip look = LoadClip("Look Around");
        AnimationClip arrest = LoadClip("Pull Heavy Object");

        if (idle == null || walk == null || run == null || look == null || arrest == null)
        {
            Debug.LogError("[GuardAnimator] A clip was not found in " + AnimFolder + " (need: Breathing Idle, Walking, Running, Look Around, Pull Heavy Object).");
            return;
        }

        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        c.AddParameter("Speed", AnimatorControllerParameterType.Float);
        c.AddParameter("Suspicious", AnimatorControllerParameterType.Bool);
        c.AddParameter("Caught", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = c.layers[0].stateMachine;

        AnimatorState sIdle = sm.AddState("Idle");
        AnimatorState sWalk = sm.AddState("Walk");
        AnimatorState sRun = sm.AddState("Run");
        AnimatorState sLook = sm.AddState("LookAround");
        AnimatorState sArrest = sm.AddState("Arrest");

        sIdle.motion = idle;
        sWalk.motion = walk;
        sRun.motion = run;
        sLook.motion = look;
        sArrest.motion = arrest;
        sm.defaultState = sIdle;

        // Idle <-> Walk <-> Run (by speed)
        Link(sIdle, sWalk, "Speed", AnimatorConditionMode.Greater, 0.1f);
        Link(sWalk, sIdle, "Speed", AnimatorConditionMode.Less, 0.1f);
        Link(sWalk, sRun, "Speed", AnimatorConditionMode.Greater, 3.5f);
        Link(sRun, sWalk, "Speed", AnimatorConditionMode.Less, 3.5f);

        // Suspicious: look around while the bool is on, then back to idle
        AnimatorStateTransition toLook = sm.AddAnyStateTransition(sLook);
        toLook.hasExitTime = false;
        toLook.duration = 0.2f;
        toLook.canTransitionToSelf = false;
        toLook.AddCondition(AnimatorConditionMode.If, 0f, "Suspicious");

        AnimatorStateTransition fromLook = sLook.AddTransition(sIdle);
        fromLook.hasExitTime = false;
        fromLook.duration = 0.2f;
        fromLook.AddCondition(AnimatorConditionMode.IfNot, 0f, "Suspicious");

        // Caught: arrest animation (trigger)
        AnimatorStateTransition toArrest = sm.AddAnyStateTransition(sArrest);
        toArrest.hasExitTime = false;
        toArrest.duration = 0.2f;
        toArrest.canTransitionToSelf = false;
        toArrest.AddCondition(AnimatorConditionMode.If, 0f, "Caught");

        EditorUtility.SetDirty(c);
        AssetDatabase.SaveAssets();
        Debug.Log("[GuardAnimator] Created " + ControllerPath);
    }

    private static void Link(AnimatorState from, AnimatorState to, string param, AnimatorConditionMode mode, float value)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(mode, value, param);
    }

    private static AnimationClip LoadClip(string fileName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(AnimFolder + fileName + ".fbx");
        foreach (Object a in assets)
        {
            AnimationClip clip = a as AnimationClip;
            if (clip != null && !clip.name.StartsWith("__preview__")) return clip;
        }
        return null;
    }
}