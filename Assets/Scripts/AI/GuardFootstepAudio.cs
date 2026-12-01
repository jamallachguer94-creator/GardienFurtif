using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays the user's own walking and running clips for a guard.
/// Step cadence follows NavMeshAgent velocity and loudness fades with
/// the distance between the guard and the player.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AudioSource))]
public sealed class GuardFootstepAudio : MonoBehaviour
{
    [Header("User Audio Clips")]
    public AudioClip walkingClip;
    public AudioClip runningClip;

    [Header("Player Distance")]
    [Tooltip("Assigned by the setup tool from MissionManager.player when available.")]
    public Transform playerTransform;
    [Min(0.1f)] public float fullVolumeDistance = 3f;
    [Min(1f)] public float maximumAudibleDistance = 24f;
    [Range(0f, 1f)] public float maximumVolume = 0.8f;

    [Header("Step Timing")]
    [Min(0.1f)] public float walkingStepInterval = 0.58f;
    [Min(0.1f)] public float runningStepInterval = 0.38f;
    [Min(0.05f)] public float minimumMovementSpeed = 0.22f;
    [Min(0.1f)] public float runningSpeed = 3.15f;

    [Header("Volume")]
    [Range(0f, 1f)] public float walkingVolume = 0.75f;
    [Range(0f, 1f)] public float runningVolume = 0.9f;
    [Range(0f, 0.15f)] public float pitchVariation = 0.04f;

    private NavMeshAgent agent;
    private AudioSource audioSource;
    private float stepTimer;

    private void Awake()
    {
        CacheComponents();
        ApplyAudioSourceSettings();
        stepTimer = Random.Range(0.05f, 0.2f);
    }

    private void Update()
    {
        if (agent == null || audioSource == null)
            CacheComponents();

        ResolvePlayer();

        if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isStopped)
        {
            stepTimer = 0f;
            return;
        }

        float speed = agent.velocity.magnitude;
        if (speed < minimumMovementSpeed)
        {
            stepTimer = 0f;
            return;
        }

        bool isRunning = speed >= runningSpeed;
        AudioClip selectedClip = isRunning ? runningClip : walkingClip;

        float interval = isRunning ? runningStepInterval : walkingStepInterval;
        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f)
            return;

        if (selectedClip != null)
        {
            float distanceGain = CalculateDistanceGain();
            if (distanceGain > 0.001f)
            {
                float movementGain = isRunning ? runningVolume : walkingVolume;
                audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
                audioSource.PlayOneShot(selectedClip,
                    maximumVolume * movementGain * distanceGain);
            }
        }

        stepTimer = interval * Random.Range(0.92f, 1.08f);
    }

    /// <summary>Called by the editor setup tool when assigning the user's MP3 files.</summary>
    public void Configure(Transform player, AudioClip walking, AudioClip running)
    {
        playerTransform = player;
        walkingClip = walking;
        runningClip = running;
        CacheComponents();
        ApplyAudioSourceSettings();
    }

    private void CacheComponents()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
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
        {
            playerTransform = player.transform;
            return;
        }

        if (Camera.main != null)
            playerTransform = Camera.main.transform;
    }

    private float CalculateDistanceGain()
    {
        // If no player/camera can be resolved, keep the sound audible rather
        // than silently disabling footsteps.
        if (playerTransform == null)
            return 1f;

        float distance = Vector3.Distance(transform.position, playerTransform.position);
        if (distance >= maximumAudibleDistance)
            return 0f;

        if (distance <= fullVolumeDistance)
            return 1f;

        float t = Mathf.InverseLerp(maximumAudibleDistance, fullVolumeDistance, distance);
        return t * t * (3f - 2f * t);
    }

    private void ApplyAudioSourceSettings()
    {
        CacheComponents();
        if (audioSource == null)
            return;

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f;
        audioSource.spatialize = false;
        audioSource.dopplerLevel = 0f;
        audioSource.spread = 8f;
        audioSource.volume = 1f;
        audioSource.pitch = 1f;
        audioSource.priority = 160;
        audioSource.rolloffMode = AudioRolloffMode.Custom;
        audioSource.minDistance = 0.1f;
        audioSource.maxDistance = maximumAudibleDistance;
        audioSource.SetCustomCurve(
            AudioSourceCurveType.CustomRolloff,
            AnimationCurve.Linear(0f, 1f, 1f, 1f));
    }
}
