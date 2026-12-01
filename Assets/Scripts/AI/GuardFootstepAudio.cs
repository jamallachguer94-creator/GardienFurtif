using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Generates subtle hard-floor guard footsteps at runtime.
/// Cadence follows NavMeshAgent velocity. Loudness is controlled by the distance
/// between the guard and the player's transform; the AudioSource remains 3D spatial.
/// No external audio files are required.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AudioSource))]
public sealed class GuardFootstepAudio : MonoBehaviour
{
    [Header("Player Distance")]
    [Tooltip("Assigned automatically by the setup tool from MissionManager.player.")]
    public Transform playerTransform;
    [Min(0.1f)] public float fullVolumeDistance = 3.0f;
    [Min(1f)] public float maximumAudibleDistance = 24f;
    [Range(0f, 1f)] public float maximumVolume = 0.82f;

    [Header("Footstep Timing")]
    [Min(0.1f)] public float walkingStepInterval = 0.56f;
    [Min(0.1f)] public float runningStepInterval = 0.36f;
    [Min(0.05f)] public float minimumMovementSpeed = 0.22f;
    [Min(0.1f)] public float runningSpeed = 3.15f;

    [Header("Sound Character")]
    [Range(0.5f, 1.5f)] public float pitchVariation = 0.10f;
    [Range(0f, 1f)] public float walkingVolume = 0.70f;
    [Range(0f, 1f)] public float runningVolume = 0.95f;

    private static AudioClip leftFootClip;
    private static AudioClip rightFootClip;

    private NavMeshAgent agent;
    private AudioSource audioSource;
    private float stepTimer;
    private bool alternateFoot;
    private bool isInitialized;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        audioSource = GetComponent<AudioSource>();
        ConfigureAudioSource();
        EnsureFootstepClips();
        stepTimer = UnityEngine.Random.Range(0.05f, 0.25f);
        isInitialized = true;
    }

    private void Update()
    {
        if (!isInitialized)
            return;

        ResolvePlayer();

        if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isStopped)
        {
            stepTimer = 0f;
            return;
        }

        float speed = agent.velocity.magnitude;
        if (speed < minimumMovementSpeed)
        {
            // Reset the timer so a guard starts with a natural step after standing still.
            stepTimer = 0f;
            return;
        }

        float speed01 = Mathf.InverseLerp(minimumMovementSpeed, runningSpeed, speed);
        float interval = Mathf.Lerp(walkingStepInterval, runningStepInterval, speed01);

        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f)
            return;

        float distanceGain = CalculateDistanceGain();
        if (distanceGain > 0.001f)
        {
            float movementGain = Mathf.Lerp(walkingVolume, runningVolume, speed01);
            float pitch = 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
            audioSource.pitch = pitch;

            AudioClip clip = alternateFoot ? leftFootClip : rightFootClip;
            audioSource.PlayOneShot(clip, maximumVolume * movementGain * distanceGain);
            alternateFoot = !alternateFoot;
        }

        // Add a small timing variation so multiple guards do not sound robotic.
        stepTimer = interval * UnityEngine.Random.Range(0.90f, 1.10f);
    }

    public void SetPlayer(Transform player)
    {
        playerTransform = player;
    }

    private void ResolvePlayer()
    {
        if (playerTransform != null)
            return;

        MissionManager mission = MissionManager.Instance;
        if (mission == null)
            mission = FindFirstObjectByType<MissionManager>();

        if (mission != null && mission.player != null)
        {
            playerTransform = mission.player.transform;
            return;
        }

        GameObject player = GameObject.Find("Ch32_Player");
        if (player == null)
        {
            try { player = GameObject.FindGameObjectWithTag("Player"); }
            catch (UnityException) { }
        }

        if (player != null)
            playerTransform = player.transform;
    }

    private float CalculateDistanceGain()
    {
        if (playerTransform == null)
            return 0f;

        float distance = Vector3.Distance(transform.position, playerTransform.position);
        if (distance >= maximumAudibleDistance)
            return 0f;

        if (distance <= fullVolumeDistance)
            return 1f;

        float t = Mathf.InverseLerp(maximumAudibleDistance, fullVolumeDistance, distance);
        // Smooth falloff: close guards are clear, distant guards fade gradually.
        return t * t * (3f - 2f * t);
    }

    private void ConfigureAudioSource()
    {
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f;
        audioSource.spatialize = false;
        audioSource.dopplerLevel = 0f;
        audioSource.spread = 12f;
        audioSource.volume = 1f;
        audioSource.pitch = 1f;
        audioSource.priority = 160;

        // The explicit player-distance curve below controls loudness. Keep the
        // Unity 3D custom curve flat so it still spatializes without double-fading.
        audioSource.rolloffMode = AudioRolloffMode.Custom;
        audioSource.minDistance = 0.1f;
        audioSource.maxDistance = maximumAudibleDistance;
        audioSource.SetCustomCurve(
            AudioSourceCurveType.CustomRolloff,
            AnimationCurve.Linear(0f, 1f, 1f, 1f));
    }

    private static void EnsureFootstepClips()
    {
        if (leftFootClip == null)
            leftFootClip = CreateProceduralFootstep("Guard_Footstep_Left", 17);

        if (rightFootClip == null)
            rightFootClip = CreateProceduralFootstep("Guard_Footstep_Right", 83);
    }

    /// <summary>
    /// A short, soft shoe-on-hard-floor impact made from filtered noise and a low thud.
    /// This is generated once at runtime to keep the feature self-contained.
    /// </summary>
    private static AudioClip CreateProceduralFootstep(string clipName, int seed)
    {
        const int sampleRate = 22050;
        const float duration = 0.19f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(seed);
        float previousNoise = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float normalizedTime = time / duration;

            float whiteNoise = (float)(random.NextDouble() * 2.0 - 1.0);
            float highPassNoise = whiteNoise - previousNoise * 0.78f;
            previousNoise = whiteNoise;

            float impactEnvelope = Mathf.Exp(-time * 31f);
            float scrapeEnvelope = Mathf.Exp(-time * 16f);
            float thudFrequency = 78f + 17f * Mathf.Exp(-time * 22f);

            float thud = Mathf.Sin(2f * Mathf.PI * thudFrequency * time) *
                         Mathf.Exp(-time * 27f) * 0.34f;

            float bodyNoise = highPassNoise * impactEnvelope * 0.21f;
            float surfaceTexture = highPassNoise * scrapeEnvelope * 0.055f;
            float heelClick = Mathf.Sin(2f * Mathf.PI * 1450f * time) *
                              Mathf.Exp(-time * 105f) * 0.045f;

            float fadeOut = 1f - Mathf.SmoothStep(0.78f, 1f, normalizedTime);
            samples[i] = (thud + bodyNoise + surfaceTexture + heelClick) * fadeOut;
        }

        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
            peak = Mathf.Max(peak, Mathf.Abs(samples[i]));

        if (peak > 0.0001f)
        {
            float normalization = 0.88f / peak;
            for (int i = 0; i < samples.Length; i++)
                samples[i] *= normalization;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
