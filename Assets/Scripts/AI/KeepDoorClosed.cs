using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Optional helper for doors that must remain closed. Uses the project's
/// supported door interface rather than the absent third-party DoorMech class.
/// </summary>
[DisallowMultipleComponent]
public sealed class KeepDoorClosed : MonoBehaviour
{
    private IGuardOperableDoor[] controlledDoors;

    private void Awake()
    {
        controlledDoors = FindDoorControllers();
        ForceClosed();
    }

    private void LateUpdate()
    {
        ForceClosed();
    }

    private IGuardOperableDoor[] FindDoorControllers()
    {
        List<IGuardOperableDoor> found = new List<IGuardOperableDoor>();
        MonoBehaviour[] components = GetComponentsInChildren<MonoBehaviour>(true);

        foreach (MonoBehaviour component in components)
        {
            if (component is IGuardOperableDoor door && !found.Contains(door))
                found.Add(door);
        }

        return found.ToArray();
    }

    private void ForceClosed()
    {
        if (controlledDoors == null)
            return;

        foreach (IGuardOperableDoor door in controlledDoors)
        {
            if (door != null)
                door.SetOpenFromGuard(false, transform.position);
        }
    }
}
