using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// When the Ch32 player sprints into a table/desk, loose objects resting on it
/// are released into physics, receive a push away from the player, and make a
/// spatial clatter sound. The table itself remains fixed in this first pass.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerMovement))]
public sealed class TabletopImpactPhysics : MonoBehaviour
{
    [Header("Sprint impact")]
    [SerializeField, Min(0.5f)] private float minimumSprintSpeed = 3.6f;
    [SerializeField, Min(0.1f)] private float tableImpactCooldown = 1.15f;

    [Header("Objects on the tabletop")]
    [SerializeField, Min(0.2f)] private float objectSearchHeight = 1.1f;
    [SerializeField, Min(0f)] private float impulseStrength = 3.8f;
    [SerializeField, Min(0f)] private float upwardImpulse = 0.45f;
    [SerializeField, Min(0.05f)] private float minimumObjectMass = 0.2f;
    [SerializeField, Min(0.05f)] private float maximumObjectMass = 2.2f;

    [Header("Impact sound and guard hearing")]
    [SerializeField, Range(0f, 1f)] private float impactVolume = 0.8f;
    [SerializeField, Min(1f)] private float soundMaxDistance = 20f;
    [SerializeField, Min(0f)] private float guardHearingRadius = 13f;

    private PlayerMovement movement;
    private AudioClip clatterClip;
    private readonly Dictionary<int, float> nextImpactByTable = new Dictionary<int, float>();

    private static readonly string[] TableNameHints =
    {
        "table", "desk", "coffee", "dining", "workstation", "bureau"
    };

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        clatterClip = CreateClatterClip();
    }

    private void OnDestroy()
    {
        if (clatterClip != null)
            Destroy(clatterClip);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit == null || hit.collider == null || movement == null)
            return;

        // A light walk or crouch should not knock things over.
        if (!movement.IsSprinting ||
            movement.IsCrouching ||
            movement.IsCaptured ||
            movement.CurrentSpeed < minimumSprintSpeed ||
            movement.MoveDirection.sqrMagnitude < 0.1f)
            return;

        Transform tableRoot = FindTableRoot(hit.collider.transform);
        if (tableRoot == null)
            return;

        int tableId = tableRoot.GetInstanceID();
        if (nextImpactByTable.TryGetValue(tableId, out float nextTime) &&
            Time.time < nextTime)
            return;

        if (!TryGetTableSurface(tableRoot, out Bounds tableFootprint, out float tabletopY))
            return;

        int knockedObjects = KnockLooseObjects(tableRoot, tableFootprint, tabletopY);
        if (knockedObjects == 0)
            return;

        nextImpactByTable[tableId] = Time.time + tableImpactCooldown;

        Vector3 impactPoint = new Vector3(
            tableFootprint.center.x,
            tabletopY,
            tableFootprint.center.z);

        PlayClatter(impactPoint);

        if (guardHearingRadius > 0f)
            NoiseEmitter.BroadcastNoise(impactPoint, guardHearingRadius);

        Debug.Log(
            "[TabletopImpactPhysics] Sprint impact knocked " + knockedObjects +
            " loose object(s) from " + tableRoot.name + ".",
            tableRoot);
    }

    private Transform FindTableRoot(Transform hitTransform)
    {
        Transform current = hitTransform;

        while (current != null && current != transform)
        {
            string objectName = current.name.ToLowerInvariant();

            for (int i = 0; i < TableNameHints.Length; i++)
            {
                if (objectName.Contains(TableNameHints[i]))
                    return current;
            }

            current = current.parent;
        }

        return null;
    }

    private bool TryGetTableSurface(
        Transform tableRoot,
        out Bounds footprint,
        out float tabletopY)
    {
        footprint = default;
        tabletopY = float.NegativeInfinity;

        Renderer[] renderers = tableRoot.GetComponentsInChildren<Renderer>(true);
        bool foundRenderer = false;
        bool foundNamedSurface = false;
        Bounds namedSurfaceBounds = default;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer item = renderers[i];
            if (item == null || !item.enabled)
                continue;

            if (!foundRenderer)
            {
                footprint = item.bounds;
                foundRenderer = true;
            }
            else
            {
                footprint.Encapsulate(item.bounds);
            }

            string childName = item.transform.name.ToLowerInvariant();
            if (childName.Contains("top") ||
                childName.Contains("surface") ||
                childName.Contains("desktop"))
            {
                if (!foundNamedSurface)
                {
                    namedSurfaceBounds = item.bounds;
                    foundNamedSurface = true;
                }
                else
                {
                    namedSurfaceBounds.Encapsulate(item.bounds);
                }
            }
        }

        if (!foundRenderer)
        {
            Collider[] colliders = tableRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider item = colliders[i];
                if (item == null || !item.enabled || item.isTrigger)
                    continue;

                if (!foundRenderer)
                {
                    footprint = item.bounds;
                    foundRenderer = true;
                }
                else
                {
                    footprint.Encapsulate(item.bounds);
                }
            }
        }

        if (!foundRenderer)
            return false;

        tabletopY = foundNamedSurface ? namedSurfaceBounds.max.y : footprint.max.y;

        // A table must be wide enough to be a genuine tabletop, not a small prop.
        return footprint.size.x >= 0.35f &&
               footprint.size.z >= 0.35f &&
               !float.IsNegativeInfinity(tabletopY);
    }

    private int KnockLooseObjects(
        Transform tableRoot,
        Bounds tableFootprint,
        float tabletopY)
    {
        Renderer[] sceneRenderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        HashSet<int> processedObjects = new HashSet<int>();
        int knocked = 0;

        float halfX = Mathf.Max(0.18f, tableFootprint.extents.x - 0.04f);
        float halfZ = Mathf.Max(0.18f, tableFootprint.extents.z - 0.04f);
        float topLimit = tabletopY + objectSearchHeight;

        Vector3 playerPushDirection = movement.MoveDirection;
        playerPushDirection.y = 0f;
        if (playerPushDirection.sqrMagnitude < 0.001f)
            playerPushDirection = transform.forward;
        playerPushDirection.Normalize();

        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            Renderer item = sceneRenderers[i];
            if (item == null || !item.enabled)
                continue;

            Transform objectRoot = FindLooseObjectRoot(item.transform, tableRoot);
            if (objectRoot == null ||
                objectRoot == transform ||
                objectRoot.IsChildOf(transform) ||
                objectRoot == tableRoot ||
                objectRoot.IsChildOf(tableRoot))
                continue;

            int objectId = objectRoot.GetInstanceID();
            if (!processedObjects.Add(objectId))
                continue;

            // Include every mesh piece belonging to one prop so multi-part objects
            // fall together instead of leaving a detached mesh behind.
            Renderer[] objectRenderers = objectRoot.GetComponentsInChildren<Renderer>(true);
            bool hasVisibleRenderer = false;
            Bounds objectBounds = default;

            for (int r = 0; r < objectRenderers.Length; r++)
            {
                Renderer childRenderer = objectRenderers[r];
                if (childRenderer == null || !childRenderer.enabled)
                    continue;

                if (!hasVisibleRenderer)
                {
                    objectBounds = childRenderer.bounds;
                    hasVisibleRenderer = true;
                }
                else
                {
                    objectBounds.Encapsulate(childRenderer.bounds);
                }
            }

            if (!hasVisibleRenderer)
                continue;

            // Only affect small objects standing on top of the table footprint.
            if (objectBounds.min.y < tabletopY - 0.10f ||
                objectBounds.center.y > topLimit)
                continue;

            if (Mathf.Abs(objectBounds.center.x - tableFootprint.center.x) >
                    halfX + objectBounds.extents.x ||
                Mathf.Abs(objectBounds.center.z - tableFootprint.center.z) >
                    halfZ + objectBounds.extents.z)
                continue;

            // Avoid treating large nearby furniture/walls as tabletop clutter.
            if (objectBounds.size.x > tableFootprint.size.x * 0.72f ||
                objectBounds.size.z > tableFootprint.size.z * 0.72f ||
                objectBounds.size.y > objectSearchHeight * 0.9f)
                continue;

            Collider[] objectColliders = objectRoot.GetComponentsInChildren<Collider>(true);
            bool hasSolidCollider = false;

            for (int c = 0; c < objectColliders.Length; c++)
            {
                Collider objectCollider = objectColliders[c];
                if (objectCollider == null || !objectCollider.enabled || objectCollider.isTrigger)
                    continue;

                MeshCollider meshCollider = objectCollider as MeshCollider;
                if (meshCollider != null && !meshCollider.convex)
                {
                    // Dynamic Rigidbody objects require convex MeshColliders.
                    meshCollider.convex = true;
                }

                hasSolidCollider = true;
            }

            if (!hasSolidCollider)
            {
                BoxCollider box = objectRoot.gameObject.AddComponent<BoxCollider>();
                box.center = objectRoot.InverseTransformPoint(objectBounds.center);

                Vector3 scale = objectRoot.lossyScale;
                box.size = new Vector3(
                    objectBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    objectBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(scale.y)),
                    objectBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
            }

            Rigidbody body = objectRoot.GetComponent<Rigidbody>();
            if (body == null)
                body = objectRoot.gameObject.AddComponent<Rigidbody>();

            body.isKinematic = false;
            body.useGravity = true;
            body.mass = Mathf.Clamp(
                objectBounds.size.x * objectBounds.size.y * objectBounds.size.z * 2.4f,
                minimumObjectMass,
                maximumObjectMass);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxAngularVelocity = 12f;
            body.WakeUp();

            Vector3 forceDirection =
                (playerPushDirection + Vector3.up * upwardImpulse).normalized;

            float speedMultiplier = Mathf.Clamp(movement.CurrentSpeed / 5.4f, 0.65f, 1.35f);
            Vector3 force = forceDirection * impulseStrength * speedMultiplier;
            Vector3 forcePoint = objectBounds.center +
                                 Vector3.up * objectBounds.extents.y * 0.35f;

            body.AddForceAtPosition(force, forcePoint, ForceMode.Impulse);
            body.AddTorque(
                new Vector3(
                    Random.Range(-0.65f, 0.65f),
                    Random.Range(-0.9f, 0.9f),
                    Random.Range(-0.65f, 0.65f)) * impulseStrength * 0.18f,
                ForceMode.Impulse);

            knocked++;
        }

        return knocked;
    }

    private Transform FindLooseObjectRoot(Transform candidate, Transform tableRoot)
    {
        Transform current = candidate;

        // The supplied building asset groups furniture under names such as
        // Stage_0_leftRoom / Stage_1_rightRoom. Stop at that group so a whole
        // room is never given one Rigidbody.
        while (current.parent != null &&
               current.parent != tableRoot &&
               !current.parent.name.StartsWith("Stage_", System.StringComparison.OrdinalIgnoreCase) &&
               current.parent != transform)
        {
            current = current.parent;
        }

        return current;
    }

    private void PlayClatter(Vector3 position)
    {
        if (clatterClip == null)
            return;

        GameObject audioObject = new GameObject("Tabletop_Clatter_Audio");
        audioObject.transform.position = position;

        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1f;
        source.maxDistance = soundMaxDistance;
        source.PlayOneShot(clatterClip, impactVolume);

        Destroy(audioObject, clatterClip.length + 0.2f);
    }

    private static AudioClip CreateClatterClip()
    {
        const int sampleRate = 44100;
        const float duration = 0.82f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(48271);

        float[] hitTimes = { 0.008f, 0.095f, 0.215f, 0.36f, 0.51f };
        float[] hitFrequencies = { 118f, 620f, 1080f, 480f, 850f };

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float sample = Mathf.Sin(2f * Mathf.PI * 105f * time) *
                           Mathf.Exp(-time * 17f) * 0.4f;

            for (int h = 0; h < hitTimes.Length; h++)
            {
                float localTime = time - hitTimes[h];
                if (localTime < 0f || localTime > 0.2f)
                    continue;

                float envelope = Mathf.Exp(-localTime * 17f);
                float tone = Mathf.Sin(2f * Mathf.PI * hitFrequencies[h] * localTime);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                sample += (tone * 0.18f + noise * 0.055f) * envelope;
            }

            float fade = Mathf.Clamp01((duration - time) / 0.06f);
            samples[i] = Mathf.Clamp(sample * fade, -0.9f, 0.9f);
        }

        AudioClip clip = AudioClip.Create(
            "GardienFurtif_TabletopClatter",
            sampleCount,
            1,
            sampleRate,
            false);

        if (clip == null || !clip.SetData(samples, 0))
        {
            if (clip != null)
                Destroy(clip);
            return null;
        }

        return clip;
    }
}
