using System;
using UnityEngine;

/// <summary>
/// Receives player and environment noise events. Nearby geometry attenuates
/// sound instead of making every wall an absolute sound barrier.
/// </summary>
public class HearingSensor : MonoBehaviour
{
    [Header("Hearing")]
    [SerializeField, Min(0f)] private float hearingMultiplier = 1f;

    [Header("Sound Occlusion")]
    [SerializeField] private bool useOcclusion = true;
    [SerializeField] private LayerMask occlusionMask = ~0;
    [SerializeField, Range(0.05f, 1f)] private float transmissionPerObstacle = 0.7f;
    [SerializeField, Min(0f)] private float earHeight = 1.4f;
    [SerializeField, Min(0f)] private float noiseSourceHeight = 0.75f;
    [SerializeField, Range(1, 16)] private int maximumOccluders = 4;

    [Header("Diagnostics")]
    [SerializeField] private bool logNoiseDebug;

    public event Action<Vector3> NoiseHeard;

    // Reused for every noise event; no per-event RaycastHit array allocation.
    private readonly RaycastHit[] occlusionHits = new RaycastHit[16];

    private void OnEnable()
    {
        NoiseSystem.NoiseEmitted += OnNoise;
    }

    private void OnDisable()
    {
        NoiseSystem.NoiseEmitted -= OnNoise;
    }

    private void OnValidate()
    {
        hearingMultiplier = Mathf.Max(0f, hearingMultiplier);
        maximumOccluders = Mathf.Clamp(maximumOccluders, 1, occlusionHits.Length);
    }

    private void OnNoise(NoiseEvent noise)
    {
        if (noise.Radius <= 0f || float.IsNaN(noise.Radius) || float.IsInfinity(noise.Radius))
            return;

        Vector3 earPosition = transform.position + Vector3.up * earHeight;
        Vector3 sourcePosition = noise.Position + Vector3.up * noiseSourceHeight;
        Vector3 toSource = sourcePosition - earPosition;
        float distance = toSource.magnitude;
        if (distance <= 0.01f)
        {
            NoiseHeard?.Invoke(noise.Position);
            return;
        }

        float effectiveRadius = noise.Radius * hearingMultiplier;
        if (effectiveRadius <= 0f)
            return;

        if (useOcclusion && effectiveRadius > 0f)
        {
            int blockerCount = CountSoundBlockers(earPosition, toSource, distance);
            for (int i = 0; i < blockerCount; i++)
                effectiveRadius *= transmissionPerObstacle;
        }

        bool heard = distance <= effectiveRadius;
        if (logNoiseDebug)
        {
            string result = heard ? "heard" : "ignored";
            Debug.Log($"[HearingSensor] {name}: {result} noise at {distance:F1} m (effective radius {effectiveRadius:F1} m, occluders {CountSoundBlockersForDebug(earPosition, toSource, distance)})", this);
        }

        if (heard)
            NoiseHeard?.Invoke(noise.Position);
    }

    private int CountSoundBlockers(Vector3 origin, Vector3 toSource, float distance)
    {
        int hitCount = Physics.RaycastNonAlloc(
            origin,
            toSource / distance,
            occlusionHits,
            distance,
            occlusionMask,
            QueryTriggerInteraction.Ignore);

        int blockers = 0;
        for (int i = 0; i < hitCount && blockers < maximumOccluders; i++)
        {
            Collider hitCollider = occlusionHits[i].collider;
            if (hitCollider == null)
                continue;

            Transform hitTransform = hitCollider.transform;

            // The guard's own body and the noise-emitting player are not obstacles.
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
                continue;
            if (hitCollider.GetComponentInParent<NoiseEmitter>() != null)
                continue;

            blockers++;
        }

        return blockers;
    }

    private int CountSoundBlockersForDebug(Vector3 origin, Vector3 toSource, float distance)
    {
        return CountSoundBlockers(origin, toSource, distance);
    }
}
