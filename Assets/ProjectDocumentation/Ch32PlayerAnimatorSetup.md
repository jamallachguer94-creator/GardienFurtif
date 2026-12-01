# Ch32 Player Movement and Animations

This setup keeps the original Player prefab and original Animator Controller intact.
The Ch32 player uses CharacterController for movement and one Animator Controller for the imported Mixamo clips.

## Required assets

The Ch32 model is:

`Assets/Prefabs/Characters/Player/Ch32_nonPBR.fbx`

The 10 animation FBX files must be under `Assets/Prefabs/Characters/animation/`:

- `Breathing Idle.fbx`
- `Walking.fbx`
- `Running.fbx`
- `Crouching.fbx`
- `Crouching Idle.fbx`
- `Crouched Walking.fbx`
- `Crouch To Stand.fbx`
- `Kneeling Down.fbx`
- `Kneeling Idle.fbx`
- `Hands Forward Gesture.fbx`

The Ch32 model must have a valid Humanoid Avatar. The generator configures the animation FBX files to use that Avatar.

## Build the Animator Controller

In Unity, wait for script compilation, then run:

`Tools > Gardien Furtif > Player > 01 - Build Connected Ch32 Animator`

This rebuilds:

`Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller`

The tool checks that all 10 animation clips and the Ch32 Humanoid Avatar are available before replacing the controller contents. It also updates the Ch32 prefab references when the prefab exists.

## Add and configure the Ch32 player

If the prefab does not exist, create it with:

`Tools > Gardien Furtif > Player > 03 - Create Ch32 Player Prefab`

Add `Ch32_Player.prefab` to the `Office_Heist` Hierarchy. Select the active Ch32 player root and run:

`Tools > Gardien Furtif > Player > 05 - Configure Ch32 Player For WASD + Animations`

This assigns the Humanoid Avatar and connected Animator Controller, links the movement and animation bridge, links Main Camera and MissionManager to `Ch32_Player`, and disables (but does not delete) the old object named `Player`.

## Controls

- No movement input: `Breathing Idle`.
- `WASD` or arrow keys: `Walking`.
- Hold `Left Shift` while moving: `Running`.
- Hold `Left Ctrl`: `Crouching`, then `Crouching Idle`.
- Move while holding `Left Ctrl`: `Crouched Walking`.
- Release `Left Ctrl`: `Crouch To Stand`, then normal locomotion.
- Capture: `Kneeling Down`, then `Kneeling Idle`.
- `Hands Forward Gesture` is an action exposed through `PlayerMovement.TriggerHandsForwardGesture()`; it has no default keyboard shortcut.

The standing Blend Tree uses normalized speed: Idle = 0, Walk = 0.5, Run = 1.
The crouch Blend Tree uses Crouch Idle = 0 and Crouched Walk = 0.5.

## Door interaction

The player can open and close normal hinged doors with the same interaction key used by mission objects (`E` by default). Approach a door until its interaction prompt appears, then press `E`. Press `E` again to close it. The moving leaf has a physical collider; the interaction zone is separate.

New builds made with `OfficeHeistLevelBuilder` create interactive doors automatically. If `OfficeHeist_Generated` is not already present in the active scene, open `Office_Heist` and run:

`Tools > Gardien Furtif > Office Heist > Build or Rebuild Level`

Run this only when the generated office root does not exist yet. If `OfficeHeist_Generated` already exists and contains your current level, do not rebuild it just to add doors.

For a scene that already contains older generated door frames or static open leaves, run this one-time, non-destructive editor tool:

`Tools > Gardien Furtif > Doors > 01 - Add Interaction To Existing Office Doors`

It detects the older horizontal and vertical frame posts or legacy static door leaves and adds hinged leaves, colliders and interaction zones. It disables only the replaced legacy leaf. Existing furniture, lights, cameras and unrelated scene objects are preserved. Save the scene with `Ctrl+S` after the tool finishes. Wide open archways remain open.

The interaction uses the existing MissionManager prompt/closest-interactable system. When another mission object is closer, that object remains the primary interaction target.

## Footstep audio and guard hearing

`NoiseEmitter` uses the same grounded movement cadence for the audible step and the gameplay noise event:

- Walking: normal-volume footsteps, every 0.52 seconds.
- Sprinting: louder, slightly higher-pitched footsteps, every 0.32 seconds.
- Crouch-walking: quiet footsteps, every 0.72 seconds.
- Idle or airborne: no footstep audio or footstep noise event.

An `AudioSource` is added automatically to the Ch32 player if it does not already have one. A short procedural footstep clip is generated at runtime as a fallback, so no extra audio download or manual clip assignment is required. A custom `AudioClip` can be assigned to the Footstep Clip field on `NoiseEmitter` later.

The existing guard-hearing radii remain unchanged: walking = 5 m, sprinting = 9 m, crouching = 1.5 m.

## Gameplay calls

A gameplay script can capture and release the player with:

```csharp
playerMovement.SetCaptured(true);  // Captured: Kneeling Down -> Kneeling Idle
playerMovement.SetCaptured(false); // Return to normal locomotion
```

Trigger the gesture with:

```csharp
playerMovement.TriggerHandsForwardGesture();
```

A gameplay script can also open or close a specific door:

```csharp
door.SetOpen(true);
door.SetOpen(false);
door.Toggle();
```

## Notes

- `PlayerMovement` handles input, movement, rotation, gravity and crouching.
- `Ch32PlayerAnimationBridge` passes player state and speed to the Animator.
- `DoorInteractable` controls the hinged door leaf, physical collider, proximity trigger and E-key interaction.
- `NoiseEmitter` stays attached to Ch32 so audible footsteps and guard hearing/stealth noise continue to work.
- Root motion is disabled; CharacterController moves the player.
- The Editor tools must be run inside Unity. Updating GitHub files does not execute Unity import, compilation, or Play Mode tests.
- There are currently no sitting animation clips or sitting state.
