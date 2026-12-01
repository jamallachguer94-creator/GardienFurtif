using UnityEngine;

/// <summary>
/// Small adapter contract shared by the two door systems already used in Gardien Furtif.
/// Guards can open/close either type without depending on a third-party DoorMech class.
/// </summary>
public interface IGuardOperableDoor
{
    bool IsOpen { get; }
    Vector3 GuardDoorWorldPosition { get; }
    void SetOpenFromGuard(bool open, Vector3 approachPosition);
}
