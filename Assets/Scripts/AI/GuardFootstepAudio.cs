using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Plays the user's walking and running clips only when the player is on
/// the same floor and within the configured short hearing distance.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AudioSource))]
public sealed class GuardFootstepAudio : MonoBehaviour
{
    [Header("User Audio Clips")]
    public AudioClip walkingClip;
    public AudioClip runningClip;

    [Header("Same Floor And Distance")]
    [Tooltip("Player transform used to check floor height and distance.")]
    public Transform playerTransform;
    [Min(0.1f)] public float maximumAudibleDistance = 3f;
    [Tooltip("Vertical difference allowed between player and guard while treating them as on the same floor.")]
    [Min(0.1f)] public float sameFloorVerticalTolerance = 1.5f;
    [Tooltip("Footsteps stay clear up to this horizontal distance, then fade to silence at 3 m.")]
    [Min(0f)] public float fullVolumeDistance = 1.25f;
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

        // Stop any currently playing step immediately when the guard is no
        // longer within the player's same-floor 3 m hearing zone.
        if (audioSource != null && audioSource.isPlaying && CalculateDistanceGain() <= 0.001f)
            audioSource.Stop();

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

    /// <summary>Assigns the user's clips and enforces the requested 3 m / same-floor rule.</summary>
    public void Configure(Transform player, AudioClip walking, AudioClip running)
    {
        playerTransform = player;
        walkingClip = walking;
        runningClip = running;

        // These are deliberately reset every time the setup tool is run,
        // including for components that already existed in the scene.
        maximumAudibleDistance = 3f;
        sameFloorVerticalTolerance = 1.5f;
        fullVolumeDistance = 1.25f;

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
        // No player reference means we cannot verify the requested conditions,
        // so stay silent rather than playing footsteps everywhere.
        if (playerTransform == null)
            return 0f;

        Vector3 playerPosition = playerTransform.position;
        Vector3 guardPosition = transform.position;

        // Different storeys in this office are separated by several metres.
        // A 1.5 m vertical tolerance allows normal pivot/capsule offsets but
        // blocks sound from guards on the floors above or below.
        float verticalDifference = Mathf.Abs(playerPosition.y - guardPosition.y);
        if (verticalDifference > sameFloorVerticalTolerance)
            return 0f;

        // Measure distance across the floor, not through the vertical axis.
        Vector2 playerXZ = new Vector2(playerPosition.x, playerPosition.z);
        Vector2 guardXZ = new Vector2(guardPosition.x, guardPosition.z);
        float horizontalDistance = Vector2.Distance(playerXZ, guardXZ);

        if (horizontalDistance >= maximumAudibleDistance)
            return 0f;

        if (horizontalDistance <= fullVolumeDistance)
            return 1f;

        float t = Mathf.InverseLerp(maximumAudibleDistance, fullVolumeDistance, horizontalDistance);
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
