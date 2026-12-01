using System;
using UnityEngine;

// Hears noises: only those whose radius reaches this guard.
public class HearingSensor : MonoBehaviour
{
    [SerializeField] private float hearingMultiplier = 1f; // 1 = normal ears, 0.5 = half as sensitive

    public event Action<Vector3> NoiseHeard;

    private void OnEnable()  { NoiseSystem.NoiseEmitted += OnNoise; }
    private void OnDisable() { NoiseSystem.NoiseEmitted -= OnNoise; }

    private void OnNoise(NoiseEvent noise)
    {
        float distance = Vector3.Distance(transform.position, noise.Position);
        float reach = noise.Radius * hearingMultiplier;

        if (distance <= reach)
        {
            Debug.Log($"[HearingSensor] {name}: HEARD noise at {distance:F1} m (radius {reach:F1} m)");
            NoiseHeard?.Invoke(noise.Position);
        }
        else
        {
            Debug.Log($"[HearingSensor] {name}: ignored noise at {distance:F1} m (radius {reach:F1} m)");
        }
    }
}