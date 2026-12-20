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

        if (linkDoorway)
            CreateDoorwayLinkIfSplit();
    }

    [Header("NavMesh doorway link")]
    [Tooltip("The office NavMesh was baked with the doors closed, so every doorway splits it. " +
             "When set, a NavMesh link is added across this doorway at start so guards can " +
             "chase and search from room to room (this script opens the door as they reach it).")]
    [SerializeField] private bool linkDoorway = true;
    [SerializeField, Min(0.2f)] private float doorwayLinkWidth = 0.8f;

    private void CreateDoorwayLinkIfSplit()
    {
        Vector3 center = GetDoorCenter();
        Vector3[] axes = { transform.forward, transform.right };

        foreach (Vector3 rawAxis in axes)
        {
            Vector3 axis = Vector3.ProjectOnPlane(rawAxis, Vector3.up);
            if (axis.sqrMagnitude < 0.01f) continue;
            axis.Normalize();

            // Try a few reaches: door frames differ in thickness.
            for (float reach = 0.8f; reach <= 1.61f; reach += 0.4f)
            {
                Vector3 wantA = center + axis * reach;
                Vector3 wantB = center - axis * reach;
                if (!NavMesh.SamplePosition(wantA, out NavMeshHit a, 0.6f, NavMesh.AllAreas) ||
                    !NavMesh.SamplePosition(wantB, out NavMeshHit b, 0.6f, NavMesh.AllAreas))
                    continue;
                if (Mathf.Abs(a.position.y - b.position.y) > 0.5f) continue;

                // A point that snapped sideways may have landed on the other side of the
                // wall; only trust points close to where we asked, on opposite sides.
                if (FlatDistance(a.position, wantA) > 0.3f || FlatDistance(b.position, wantB) > 0.3f)
                    continue;

                // Both sides on the NavMesh. If they already connect by a short path,
                // this axis is open in the bake; still check the other axis.
                NavMeshPath path = new NavMeshPath();
                if (NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete &&
                    PathLength(path) < Vector3.Distance(a.position, b.position) * 2f)
                    break;

                GameObject linkObject = new GameObject("DoorwayNavLink");
                linkObject.transform.SetParent(transform, false);
                linkObject.transform.SetPositionAndRotation(center, Quaternion.identity);
                linkObject.transform.localScale = Vector3.one;

                Unity.AI.Navigation.NavMeshLink link = linkObject.AddComponent<Unity.AI.Navigation.NavMeshLink>();
                // Link points are local to the link object, which may sit under a scaled parent.
                link.startPoint = linkObject.transform.InverseTransformPoint(a.position);
                link.endPoint = linkObject.transform.InverseTransformPoint(b.position);
                link.width = doorwayLinkWidth;
                link.bidirectional = true;
                return;
            }
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    private static float PathLength(NavMeshPath path)
    {
        float length = 0f;
        for (int i = 1; i < path.corners.Length; i++)
            length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        return length;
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
