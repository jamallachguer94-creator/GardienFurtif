using System;
using UnityEngine;

/// <summary>
/// Emits gameplay noise events for guard hearing and plays audible footsteps.
/// Attach to the Player root.
/// Other systems can subscribe to NoiseEmitter.OnNoiseEmitted.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
[RequireComponent(typeof(CharacterController))]
public sealed class NoiseEmitter : MonoBehaviour
{
    /// <summary>Event signature: noise world position, then noise radius in metres.</summary>
    public static event Action<Vector3, float> OnNoiseEmitted;

    [Header("Footstep noise radius (metres)")]
    [SerializeField, Min(0f)] private float walkingRadius = 5f;
    [SerializeField, Min(0f)] private float sprintingRadius = 9f;
    [SerializeField, Min(0f)] private float crouchingRadius = 1.5f;

    [Header("Footstep timing (seconds)")]
    [SerializeField, Min(0.05f)] private float walkingInterval = 0.52f;
    [SerializeField, Min(0.05f)] private float sprintingInterval = 0.32f;
    [SerializeField, Min(0.05f)] private float crouchingInterval = 0.72f;
    [SerializeField, Min(0f)] private float minimumMovementSpeed = 0.15f;

    [Header("Footstep audio")]
    [Tooltip("Optional custom footstep AudioClip. A generated soft footstep is used when this is empty.")]
    [SerializeField] private AudioClip footstepClip;
    [Tooltip("Optional AudioSource. One is created automatically when empty.")]
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField, Range(0f, 1f)] private float walkingVolume = 0.38f;
    [SerializeField, Range(0f, 1f)] private float sprintingVolume = 0.52f;
    [SerializeField, Range(0f, 1f)] private float crouchingVolume = 0.14f;

    private PlayerMovement movement;
    private float stepTimer;
    private bool ownsGeneratedClip;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        ConfigureFootstepAudio();
    }

    private void OnDestroy()
    {
        if (ownsGeneratedClip && footstepClip != null)
        {
            Destroy(footstepClip);
        }
    }

    private void Update()
    {
        if (movement == null || !movement.IsGrounded || movement.ActualPlanarSpeed < minimumMovementSpeed)
        {
            stepTimer = 0f;
            return;
        }

        bool crouching = movement.IsCrouching;
        bool sprinting = !crouching && movement.IsSprinting;

        float interval = crouching ? crouchingInterval : (sprinting ? sprintingInterval : walkingInterval);
        float radius = crouching ? crouchingRadius : (sprinting ? sprintingRadius : walkingRadius);

        stepTimer += Time.deltaTime;
        if (stepTimer >= interval)
        {
            stepTimer = 0f;

            // Keep audible footsteps and guard-hearing events on the same cadence.
            PlayFootstep(crouching, sprinting);
            BroadcastNoise(transform.position, radius);
        }
    }

    private void ConfigureFootstepAudio()
    {
        if (footstepAudioSource == null)
        {
            footstepAudioSource = GetComponent<AudioSource>();
        }

        if (footstepAudioSource == null)
        {
            footstepAudioSource = gameObject.AddComponent<AudioSource>();
        }

        footstepAudioSource.playOnAwake = false;
        footstepAudioSource.loop = false;
        footstepAudioSource.spatialBlend = 1f;
        footstepAudioSource.dopplerLevel = 0f;
        footstepAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        footstepAudioSource.minDistance = 1f;
        footstepAudioSource.maxDistance = 14f;

        if (footstepClip == null)
        {
            footstepClip = CreateProceduralFootstepClip();
            ownsGeneratedClip = footstepClip != null;
        }
    }

    private void PlayFootstep(bool crouching, bool sprinting)
    {
        if (footstepAudioSource == null || footstepClip == null)
        {
            return;
        }

        float basePitch = crouching ? 0.94f : (sprinting ? 1.08f : 1f);
        footstepAudioSource.pitch = UnityEngine.Random.Range(basePitch - 0.025f, basePitch + 0.025f);

        float volume = crouching ? crouchingVolume : (sprinting ? sprintingVolume : walkingVolume);
        footstepAudioSource.PlayOneShot(footstepClip, volume);
    }

    /// <summary>
    /// Creates a short, soft impact with a low thump and light surface texture.
    /// This fallback means the player has footsteps even without an imported audio asset.
    /// </summary>
    private static AudioClip CreateProceduralFootstepClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.22f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(1731);

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float attack = Mathf.Clamp01(time / 0.003f);
            float bodyEnvelope = Mathf.Exp(-time * 25f);
            float textureEnvelope = Mathf.Exp(-time * 38f);

            // A short low-frequency impact plus a quiet noise layer gives a soft shoe-on-floor effect.
            float bodyPhase = 2f * Mathf.PI * (95f * time - (30f / duration) * time * time);
            float body = Mathf.Sin(bodyPhase) * bodyEnvelope * 0.58f;
            float heel = Mathf.Sin(2f * Mathf.PI * 180f * time) * Mathf.Exp(-time * 55f) * 0.16f;
            float texture = ((float)random.NextDouble() * 2f - 1f) * textureEnvelope * 0.10f;

            samples[i] = Mathf.Clamp((body + heel + texture) * attack, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("GardienFurtif_ProceduralFootstep", sampleCount, 1, sampleRate, false);
        if (clip == null || !clip.SetData(samples, 0))
        {
            if (clip != null)
            {
                Destroy(clip);
            }

            return null;
        }

        return clip;
    }

    /// <summary>Call this from a thrown object, bottle, or other gameplay noise source.</summary>
    public static void BroadcastNoise(Vector3 worldPosition, float radius)
    {
        if (radius <= 0f) return;
        OnNoiseEmitted?.Invoke(worldPosition, radius);
    }

    /// <summary>Convenience instance method for scripts that hold a reference to this component.</summary>
    public void EmitNoiseAt(Vector3 worldPosition, float radius)
    {
        BroadcastNoise(worldPosition, radius);
    }
}
