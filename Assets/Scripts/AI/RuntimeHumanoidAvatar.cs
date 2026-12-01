using System.Collections.Generic;
using UnityEngine;

// Builds a Humanoid Avatar at runtime for a rigged GLB character (Mixamo-style bone names,
// like Ready Player Me). glTFast cannot create Humanoid avatars at import time.
// The character is modelled in A-pose (arms down), but Mixamo animations expect a T-pose.
// So the arms are raised to T-pose only while the avatar is built, then restored.
[RequireComponent(typeof(Animator))]
public class RuntimeHumanoidAvatar : MonoBehaviour
{
    private readonly List<Transform> raisedBones = new List<Transform>();
    private readonly List<Quaternion> savedRotations = new List<Quaternion>();

    private void Awake()
    {
        Animator animator = GetComponent<Animator>();

        // Unity human bone name -> bone name in this character
        Dictionary<string, string> map = new Dictionary<string, string>
        {
            {"Hips", "Hips"}, {"Spine", "Spine"}, {"Chest", "Spine1"}, {"UpperChest", "Spine2"},
            {"Neck", "Neck"}, {"Head", "Head"},
            {"LeftShoulder", "LeftShoulder"}, {"LeftUpperArm", "LeftArm"},
            {"LeftLowerArm", "LeftForeArm"}, {"LeftHand", "LeftHand"},
            {"RightShoulder", "RightShoulder"}, {"RightUpperArm", "RightArm"},
            {"RightLowerArm", "RightForeArm"}, {"RightHand", "RightHand"},
            {"LeftUpperLeg", "LeftUpLeg"}, {"LeftLowerLeg", "LeftLeg"},
            {"LeftFoot", "LeftFoot"}, {"LeftToes", "LeftToeBase"},
            {"RightUpperLeg", "RightUpLeg"}, {"RightLowerLeg", "RightLeg"},
            {"RightFoot", "RightFoot"}, {"RightToes", "RightToeBase"}
        };

        // Fingers: LeftThumbProximal -> LeftHandThumb1, ... LeftLittleDistal -> LeftHandPinky3
        string[] sides = { "Left", "Right" };
        string[] unityFinger = { "Thumb", "Index", "Middle", "Ring", "Little" };
        string[] charFinger = { "Thumb", "Index", "Middle", "Ring", "Pinky" };
        string[] joints = { "Proximal", "Intermediate", "Distal" };
        foreach (string side in sides)
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++)
                    map[side + unityFinger[f] + joints[j]] = side + "Hand" + charFinger[f] + (j + 1);

        // All transforms of the character, found by name
        Dictionary<string, Transform> all = new Dictionary<string, Transform>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            string cleanName = t.name.Replace("mixamorig:", "");
            if (!all.ContainsKey(cleanName)) all.Add(cleanName, t);
        }

        // 1) Raise both arms to T-pose (temporarily)
        float leftAngle = RaiseArmToTPose(all, "LeftArm", "LeftForeArm");
        float rightAngle = RaiseArmToTPose(all, "RightArm", "RightForeArm");

        // 2) Skeleton description in T-pose
        List<SkeletonBone> skeleton = new List<SkeletonBone>();
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            SkeletonBone sb = new SkeletonBone();
            sb.name = t.name;
            sb.position = t.localPosition;
            sb.rotation = t.localRotation;
            sb.scale = t.localScale;
            skeleton.Add(sb);
        }

        List<HumanBone> humanBones = new List<HumanBone>();
        List<string> missing = new List<string>();
        foreach (KeyValuePair<string, string> pair in map)
        {
            if (!all.TryGetValue(pair.Value, out Transform bone))
            {
                missing.Add(pair.Key + " (" + pair.Value + ")");
                continue;
            }

            HumanBodyBones id = (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), pair.Key);
            HumanBone hb = new HumanBone();
            hb.humanName = HumanTrait.BoneName[(int)id];
            hb.boneName = bone.name;
            hb.limit.useDefaultValues = true;
            humanBones.Add(hb);
        }

        HumanDescription desc = new HumanDescription();
        desc.human = humanBones.ToArray();
        desc.skeleton = skeleton.ToArray();
        desc.upperArmTwist = 0.5f;
        desc.lowerArmTwist = 0.5f;
        desc.upperLegTwist = 0.5f;
        desc.lowerLegTwist = 0.5f;
        desc.armStretch = 0.05f;
        desc.legStretch = 0.05f;
        desc.feetSpacing = 0f;
        desc.hasTranslationDoF = false;

        Avatar avatar = AvatarBuilder.BuildHumanAvatar(gameObject, desc);
        avatar.name = name + "_RuntimeAvatar";

        // 3) Put the arms back in their original pose
        for (int i = 0; i < raisedBones.Count; i++)
            raisedBones[i].localRotation = savedRotations[i];

        string leftX = "n/a";
        if (all.TryGetValue("LeftArm", out Transform leftArm))
            leftX = transform.InverseTransformPoint(leftArm.position).x.ToString("F2");

        Debug.Log($"[Avatar] {name}: valid = {avatar.isValid}, mapped bones = {humanBones.Count}, " +
                  $"missing = {(missing.Count == 0 ? "none" : string.Join(", ", missing))}, " +
                  $"LeftArm local x = {leftX}, T-pose fix: left {leftAngle:F0} deg, right {rightAngle:F0} deg");

        if (avatar.isValid)
        {
            animator.avatar = avatar;
            animator.applyRootMotion = false;
        }
    }

    // Rotates the upper arm (in the frontal plane) until the arm points straight out sideways.
    // Returns the angle applied. The original rotation is saved and restored after the build.
    private float RaiseArmToTPose(Dictionary<string, Transform> all, string upperName, string lowerName)
    {
        if (!all.TryGetValue(upperName, out Transform upper)) return 0f;
        if (!all.TryGetValue(lowerName, out Transform lower)) return 0f;

        Vector3 dir = lower.position - upper.position;
        Vector3 flat = Vector3.ProjectOnPlane(dir, transform.forward);
        if (flat.sqrMagnitude < 0.0001f) return 0f;

        Vector3 outward = Vector3.Dot(dir, transform.right) >= 0f ? transform.right : -transform.right;
        Quaternion delta = Quaternion.FromToRotation(flat.normalized, outward);

        raisedBones.Add(upper);
        savedRotations.Add(upper.localRotation);
        upper.rotation = delta * upper.rotation;

        return Quaternion.Angle(Quaternion.identity, delta);
    }
}