using UnityEngine;

/// <summary>
/// Connects Miloud's GuardClassFSM catch event to Jamal's mission failure system.
/// Attach this to every guard root that has GuardClassFSM.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(GuardClassFSM))]
public sealed class GuardMissionFailBridge : MonoBehaviour
{
    private GuardClassFSM guard;

    private void Awake()
    {
        guard = GetComponent<GuardClassFSM>();
    }

    private void OnEnable()
    {
        if (guard == null)
            guard = GetComponent<GuardClassFSM>();

        if (guard != null)
            guard.PlayerCaught += HandlePlayerCaught;
    }

    private void OnDisable()
    {
        if (guard != null)
            guard.PlayerCaught -= HandlePlayerCaught;
    }

    private void HandlePlayerCaught()
    {
        MissionManager mission = MissionManager.Instance;
        if (mission == null)
            mission = FindFirstObjectByType<MissionManager>();

        if (mission == null)
        {
            Debug.LogWarning("[GuardMissionFailBridge] A guard caught the player, but no MissionManager exists in the active scene.", this);
            return;
        }

        mission.FailMission("You were caught by " + gameObject.name + ".");
    }
}
