using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Opens the existing project door components when a guard approaches.
/// Works with both HouseDoorInteraction and DoorInteractable through
/// IGuardOperableDoor. It deliberately does not depend on a missing DoorMech type.
/// </summary>
[DisallowMultipleComponent]
public sealed class GuardDoor : MonoBehaviour
{
    [Header("Guard interaction")]
    [SerializeField, Min(0.5f)] private float openDistance = 2.4f;
    [SerializeField, Min(0.5f)] private float keepOpenDistance = 3.0f;
    [SerializeField, Min(0f)] private float closeDelay = 0.8f;
    [SerializeField, Min(0.1f)] private float scanInterval = 0.1f;
    [SerializeField, Min(0.1f)] private float maxHeightDifference = 1.8f;

    private IGuardOperableDoor[] controlledDoors;
    private NavMeshAgent[] agents;
    private float nextScanTime;
    private float lastGuardNearTime;
    private bool openedByGuard;

    private void Awake()
    {
        controlledDoors = FindDoorControllers();
        if (controlledDoors.Length == 0)
        {
            Debug.LogWarning(
                "[GuardDoor] No HouseDoorInteraction or DoorInteractable was found on this object or its children. The guard door controller is disabled.",
                this);
            enabled = false;
            return;
        }
    }

    private void Start()
    {
        agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
    }

    private void Update()
    {
        if (Time.time < nextScanTime)
            return;

        nextScanTime = Time.time + scanInterval;

        if (agents == null || agents.Length == 0)
            agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);

        Vector3 approachPosition;
        bool guardClose = IsGuardNearDoor(out approachPosition);

        if (guardClose)
        {
            lastGuardNearTime = Time.time;
            SetDoorsOpen(true, approachPosition);
            openedByGuard = true;
            return;
        }

        if (openedByGuard && Time.time - lastGuardNearTime >= closeDelay)
        {
            SetDoorsOpen(false, transform.position);
            openedByGuard = false;
        }
    }

    private IGuardOperableDoor[] FindDoorControllers()
    {
        List<IGuardOperableDoor> found = new List<IGuardOperableDoor>();

        MonoBehaviour[] localComponents = GetComponents<MonoBehaviour>();
        AddDoorControllers(localComponents, found);

        if (found.Count == 0)
            AddDoorControllers(GetComponentsInChildren<MonoBehaviour>(true), found);

        if (found.Count == 0)
            AddDoorControllers(GetComponentsInParent<MonoBehaviour>(true), found);

        return found.ToArray();
    }

    private static void AddDoorControllers(
        MonoBehaviour[] components,
        List<IGuardOperableDoor> destination)
    {
        if (components == null)
            return;

        foreach (MonoBehaviour component in components)
        {
            if (component == null || !(component is IGuardOperableDoor door))
                continue;

            if (!destination.Contains(door))
                destination.Add(door);
        }
    }

    private bool IsGuardNearDoor(out Vector3 closestGuardPosition)
    {
        closestGuardPosition = transform.position;
        float bestDistance = float.PositiveInfinity;
        bool found = false;

        Vector3 doorPosition = GetDoorCenter();

        if (agents == null)
            return false;

        for (int i = 0; i < agents.Length; i++)
        {
            NavMeshAgent agent = agents[i];
            if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
                continue;

            // Only security guards should operate these doors; ignore any other agent.
            if (agent.GetComponentInParent<GuardClassFSM>() == null)
                continue;

            Vector3 guardPosition = agent.transform.position;
            if (Mathf.Abs(guardPosition.y - doorPosition.y) > maxHeightDifference)
                continue;

            Vector3 flatOffset = guardPosition - doorPosition;
            flatOffset.y = 0f;
            float distance = flatOffset.magnitude;

            float allowedDistance = openedByGuard ? keepOpenDistance : openDistance;
            if (distance > allowedDistance || distance >= bestDistance)
                continue;

            bestDistance = distance;
            closestGuardPosition = guardPosition;
            found = true;
        }

        return found;
    }

    private Vector3 GetDoorCenter()
    {
        if (controlledDoors == null || controlledDoors.Length == 0)
            return transform.position;

        Vector3 sum = Vector3.zero;
        int count = 0;

        foreach (IGuardOperableDoor door in controlledDoors)
        {
            if (door == null)
                continue;

            sum += door.GuardDoorWorldPosition;
            count++;
        }

        return count > 0 ? sum / count : transform.position;
    }

    private void SetDoorsOpen(bool open, Vector3 approachPosition)
    {
        if (controlledDoors == null)
            return;

        foreach (IGuardOperableDoor door in controlledDoors)
        {
            if (door != null)
                door.SetOpenFromGuard(open, approachPosition);
        }
    }
}
