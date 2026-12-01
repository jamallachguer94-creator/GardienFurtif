using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// Builds a Humanoid Avatar at runtime for a character with a 3ds Max "Bip001" skeleton
// imported from a GLB file (glTFast cannot create Humanoid avatars by itself).
// Put it on an EMPTY PARENT (position/rotation/scale clean) that contains the model.
[RequireComponent(typeof(Animator))]
public class BipedHumanoidAvatar : MonoBehaviour
{
    [Tooltip("Also straighten the legs and make the feet face forward while building the avatar (like the arms).")]
    [SerializeField] private bool straightenLegs = true;

    private void Awake()
    {
        Animator animator = GetComponent<Animator>();

        if (transform.localRotation != Quaternion.identity || transform.localScale != Vector3.one)
            Debug.LogWarning($"[Avatar] {name}: this object should have rotation (0,0,0) and scale (1,1,1). Put the model INSIDE an empty parent and put this script on the parent.", this);

        // 1. Index every bone by its name without the "_NN" number glTFast adds at the end.
        Transform[] all = GetComponentsInChildren<Transform>(true);
        Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        foreach (Transform t in all)
        {
            string clean = Regex.Replace(t.name, @"_\d+$", "");
            if (!bones.ContainsKey(clean)) bones.Add(clean, t);
        }

        // 2. Map Unity humanoid bones to this rig's bones.
        List<HumanBone> human = new List<HumanBone>();
        List<string> missing = new List<string>();
        List<Transform> mapped = new List<Transform>();

        Map(bones, human, missing, mapped, "Hips", "Bip001 Spine");        // the bone the legs hang from
        Map(bones, human, missing, mapped, "Spine", "Bip001 Spine1");
        Map(bones, human, missing, mapped, "Chest", "Bip001 Spine2");
        Map(bones, human, missing, mapped, "UpperChest", "Bip001 Neck");   // head and shoulders hang from it
        Map(bones, human, missing, mapped, "Head", "Bip001 Head");

        string[,] fingers =
        {
            { "Thumb",  "Finger0", "Finger01", "Finger02" },
            { "Index",  "Finger1", "Finger11", "Finger12" },
            { "Middle", "Finger2", "Finger21", "Finger22" }
        };

        foreach (string side in new[] { "Left", "Right" })
        {
            string s = side == "Left" ? "L" : "R";
            Map(bones, human, missing, mapped, side + "Shoulder", "Bip001 " + s + " Clavicle");
            Map(bones, human, missing, mapped, side + "UpperArm", "Bip001 " + s + " UpperArm");
            Map(bones, human, missing, mapped, side + "LowerArm", "Bip001 " + s + " Forearm");
            Map(bones, human, missing, mapped, side + "Hand", "Bip001 " + s + " Hand");
            Map(bones, human, missing, mapped, side + "UpperLeg", "Bip001 " + s + " Thigh");
            Map(bones, human, missing, mapped, side + "LowerLeg", "Bip001 " + s + " Calf");
            Map(bones, human, missing, mapped, side + "Foot", "Bip001 " + s + " Foot");
            // Toes are NOT mapped on purpose.

            for (int f = 0; f < 3; f++)
            {
                Map(bones, human, missing, mapped, side + " " + fingers[f, 0] + " Proximal", "Bip001 " + s + " " + fingers[f, 1]);
                Map(bones, human, missing, mapped, side + " " + fingers[f, 0] + " Intermediate", "Bip001 " + s + " " + fingers[f, 2]);
                Map(bones, human, missing, mapped, side + " " + fingers[f, 0] + " Distal", "Bip001 " + s + " " + fingers[f, 3]);
            }
        }

        string[] required =
        {
            "Hips", "Spine", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot"
        };
        foreach (string r in required)
        {
            if (missing.Contains(r))
            {
                Debug.LogError($"[Avatar] {name}: required bone '{r}' not found, avatar NOT built.", this);
                return;
            }
        }

        // 2b. Loose parts (hair, cloth bones, rigid meshes) must follow the nearest body bone.
        AttachStrayBones(bones["Bip001 Spine"], mapped);
        AttachRigidMeshes(mapped);
        all = GetComponentsInChildren<Transform>(true);

        // 3. The animations expect a T-pose. We raise and straighten both arms for a moment
        //    (and, if enabled, straighten the legs and turn the feet forward), build the avatar,
        //    then put everything back.
        Dictionary<Transform, Quaternion> saved = new Dictionary<Transform, Quaternion>();

        Transform lUpper = bones["Bip001 L UpperArm"];
        Transform lLower = bones["Bip001 L Forearm"];
        Transform lHand = bones["Bip001 L Hand"];
        Transform rUpper = bones["Bip001 R UpperArm"];
        Transform rLower = bones["Bip001 R Forearm"];
        Transform rHand = bones["Bip001 R Hand"];

        Vector3 toLeft = lUpper.position - rUpper.position;
        toLeft.y = 0f;
        toLeft.Normalize();
        Vector3 forward = Vector3.Cross(Vector3.up, toLeft); // the way the character faces

        float leftDeg = StraightenArm(lUpper, lLower, lHand, toLeft, saved);
        float rightDeg = StraightenArm(rUpper, rLower, rHand, -toLeft, saved);

        string legReport = "legs not touched";
        if (straightenLegs)
            legReport = "legs before fix [" + FixLeg("L", bones, forward, saved) + " | " + FixLeg("R", bones, forward, saved) + "]";

        // 4. Record the skeleton exactly as it is now (every object, including the model root).
        SkeletonBone[] skeleton = new SkeletonBone[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            skeleton[i] = new SkeletonBone
            {
                name = all[i].name,
                position = all[i].localPosition,
                rotation = all[i].localRotation,
                scale = all[i].localScale
            };
        }

        HumanDescription desc = new HumanDescription
        {
            human = human.ToArray(),
            skeleton = skeleton,
            upperArmTwist = 0.5f,
            lowerArmTwist = 0.5f,
            upperLegTwist = 0.5f,
            lowerLegTwist = 0.5f,
            armStretch = 0.05f,
            legStretch = 0.05f,
            feetSpacing = 0f,
            hasTranslationDoF = false
        };

        Avatar avatar = AvatarBuilder.BuildHumanAvatar(gameObject, desc);

        // 5. Put everything back as it was.
        foreach (KeyValuePair<Transform, Quaternion> kv in saved)
            kv.Key.localRotation = kv.Value;

        string missingText = missing.Count == 0 ? "none" : string.Join(", ", missing);
        Debug.Log($"[Avatar] {name}: valid = {avatar.isValid}, human = {avatar.isHuman}, mapped bones = {human.Count}, missing = {missingText}, T-pose fix: left {leftDeg:F0} deg, right {rightDeg:F0} deg, {legReport}");

        if (!avatar.isValid)
        {
            Debug.LogError($"[Avatar] {name}: the avatar is NOT valid.", this);
            return;
        }

        avatar.name = name + "_RuntimeAvatar";
        animator.avatar = avatar;
        animator.applyRootMotion = false;
    }

    private static void Map(Dictionary<string, Transform> bones, List<HumanBone> human, List<string> missing, List<Transform> mapped, string humanName, string rigName)
    {
        if (!bones.TryGetValue(rigName, out Transform t))
        {
            missing.Add(humanName);
            return;
        }

        HumanBone hb = new HumanBone();
        hb.boneName = t.name;
        hb.humanName = humanName;
        hb.limit.useDefaultValues = true;
        human.Add(hb);

        if (!humanName.Contains(" ")) mapped.Add(t); // main body bones only (finger names contain spaces)
    }

    // Bones that hang from the Pelvis next to the Hips bone (cloth, pockets) would stay behind
    // when the body moves. Attach each one to the nearest body bone, keeping its world position.
    private void AttachStrayBones(Transform hips, List<Transform> mapped)
    {
        List<Transform> strays = new List<Transform>();
        Transform child = hips;
        Transform parent = hips.parent;
        while (parent != null && parent.name.StartsWith("Bip001"))
        {
            foreach (Transform sibling in parent)
                if (sibling != child) strays.Add(sibling);

            child = parent;
            parent = parent.parent;
        }

        foreach (Transform stray in strays)
        {
            Transform target = Nearest(stray.position, mapped);
            stray.SetParent(target, true);
            Debug.Log($"[Avatar] {name}: extra bone '{stray.name}' attached to '{target.name}'");
        }
    }

    // Meshes that are not skinned and not under any body bone would never move: attach them too.
    private void AttachRigidMeshes(List<Transform> mapped)
    {
        foreach (MeshRenderer mr in GetComponentsInChildren<MeshRenderer>(true))
        {
            Transform t = mr.transform;
            if (IsUnderAny(t, mapped)) continue;

            Transform target = Nearest(mr.bounds.center, mapped);
            t.SetParent(target, true);
            Debug.Log($"[Avatar] {name}: rigid mesh '{t.name}' attached to '{target.name}'");
        }
    }

    private static bool IsUnderAny(Transform t, List<Transform> list)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (list.Contains(p)) return true;
        return false;
    }

    private static Transform Nearest(Vector3 point, List<Transform> candidates)
    {
        Transform best = candidates[0];
        float bestSqr = float.MaxValue;
        foreach (Transform c in candidates)
        {
            float sqr = (c.position - point).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = c;
            }
        }
        return best;
    }

    // Points the upper arm and the forearm along "dir" (sideways, level). Returns the angle used.
    private static float StraightenArm(Transform upper, Transform lower, Transform hand, Vector3 dir, Dictionary<Transform, Quaternion> saved)
    {
        saved[upper] = upper.localRotation;
        saved[lower] = lower.localRotation;

        Quaternion q = Quaternion.FromToRotation(lower.position - upper.position, dir);
        upper.rotation = q * upper.rotation;

        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, dir) * lower.rotation;

        return Quaternion.Angle(Quaternion.identity, q);
    }

    // Makes the thigh and the calf point straight down, then turns the foot so it faces forward.
    // Returns a short text with the angles found BEFORE the fix (for the log).
    private static string FixLeg(string s, Dictionary<string, Transform> bones, Vector3 forward, Dictionary<Transform, Quaternion> saved)
    {
        Transform thigh = bones["Bip001 " + s + " Thigh"];
        Transform calf = bones["Bip001 " + s + " Calf"];
        Transform foot = bones["Bip001 " + s + " Foot"];
        bones.TryGetValue("Bip001 " + s + " Toe0", out Transform toe);
        Transform tip = null;
        if (toe != null) bones.TryGetValue("Bip001 " + s + " Toe0Nub", out tip);

        // Report (before the fix)
        float thighDeg = Vector3.Angle(calf.position - thigh.position, Vector3.down);
        float calfDeg = Vector3.Angle(foot.position - calf.position, Vector3.down);
        string footText = "toe bone not found";
        if (toe != null)
        {
            Vector3 d = toe.position - foot.position;
            footText = $"foot->toe pitch {Pitch(d):F0} yaw {Yaw(d, forward):F0}";
        }
        string report = $"{s}: thigh {thighDeg:F0}, calf {calfDeg:F0}, {footText}";

        // Fix
        saved[thigh] = thigh.localRotation;
        saved[calf] = calf.localRotation;
        saved[foot] = foot.localRotation;

        thigh.rotation = Quaternion.FromToRotation(calf.position - thigh.position, Vector3.down) * thigh.rotation;
        calf.rotation = Quaternion.FromToRotation(foot.position - calf.position, Vector3.down) * calf.rotation;

        // Turn the foot around the vertical axis so the toe points forward (yaw only, pitch is kept).
        if (toe != null)
        {
            float yaw = Yaw(toe.position - foot.position, forward);
            foot.rotation = Quaternion.AngleAxis(-yaw, Vector3.up) * foot.rotation;
        }

        return report;
    }

    private static float Pitch(Vector3 d)
    {
        return Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
    }

    private static float Yaw(Vector3 d, Vector3 forward)
    {
        d.y = 0f;
        return Vector3.SignedAngle(forward, d, Vector3.up);
    }
}