# Guard AI Integration Notes

## Integration branch

This work is isolated on `integration/guard-ai`.

Source branches remain unchanged:
- `feature/office-rebuild-low-spec` — Jamal's office, player, mission, door and UI work.
- `feature/guard-ai` — Miloud's guard AI, sensors, patrol, NavMesh and animation assets.

The user's original `Assets/Scenes/Office_Heist.unity` scene was not edited by this integration.

## Repairs included

1. Replaced the missing third-party `DoorMech` dependency with `IGuardOperableDoor`.
2. Adapted both existing door systems (`HouseDoorInteraction` and `DoorInteractable`) so guard AI can open and close them.
3. Updated `GuardDoor`, `KeepDoorClosed`, `AddGuardDoors` and `DoorReport` to use the project door interface.
4. Added `GuardMissionFailBridge`, which connects `GuardClassFSM.PlayerCaught` to `MissionManager.FailMission`.
5. Added the mission-failure bridge to the `Guard1` prefab.
6. Added an Editor setup tool that assigns each guard to the closest patrol route on its floor and adds the mission bridge to guards already present in an open scene.

## Safe Unity test

1. Check out or pull the `integration/guard-ai` branch in GitHub Desktop.
2. Open the Unity project and wait for script compilation and package resolution.
3. Open `Assets/Office_Heist_Guards.unity` first. This is Miloud's isolated guard test scene; it does not replace the customized `Office_Heist` scene.
4. Run **Tools > Gardien Furtif > Guard AI > Setup Patrol Routes + Mission Bridge**.
5. Review the assigned `Patrol Route` references on the guards, then save the test scene.
6. Enter Play mode and check the Console for compile/runtime errors. Test patrol, vision, hearing, doors and catch/fail behavior.

## Known verification limits

- Unity compilation and Play mode have not been run by the repository integration process. They must be checked in the Unity Editor.
- Miloud's `Guard1` prefab is still a capsule placeholder and has no child Animator. The guard models and animation assets are present, but visual rig/controller hookup still needs to be checked in Unity.
- Do not merge this integration branch into `main` until the Unity test scene and the main project scene have been reviewed.
