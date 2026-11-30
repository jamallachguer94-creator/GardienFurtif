# Ch32 Player Animator Setup

This setup is intentionally non-destructive. It keeps the original
`AC_Ch32_Player.controller` and creates a separate generated controller.

## Required imported assets

The tools expect these files under `Assets/Prefabs/Characters/animation/`:

- `Breathing Idle.fbx`
- `Walking.fbx`
- `Running.fbx`
- `Crouching Idle.fbx`
- `Crouched Walking.fbx`
- `Crouching.fbx`
- `Crouch To Stand.fbx`
- `Kneeling Down.fbx`
- `Kneeling Idle.fbx`

Each animation FBX should be Humanoid and use Copy From Other Avatar with the
`Ch32_nonPBR` avatar. The model FBX should create its own Humanoid Avatar.

## Generate the connected controller

In Unity, wait for script compilation, then run:

`Tools > Gardien Furtif > Player > 01 - Build Connected Ch32 Animator`

This creates:

`Assets/Prefabs/Characters/Animator/AC_Ch32_Player_Connected.controller`

The generator configures:
- `Speed` (Float): 1D blend trees for Idle / Walk / Run and Crouch Idle / Crouch Walk.
- `IsCrouching` (Bool): switches between standing and crouched locomotion.
- `Capture` (Trigger): starts Kneeling Down.
- `IsCaptured` (Bool): holds Kneeling Idle until gameplay releases the player.

Loop settings are applied from the generator: locomotion/idle loops are enabled;
crouch entry, stand-up and kneeling-down clips are one-shot; kneeling idle loops.

## Assign to a Player hierarchy

After a Player root with `PlayerMovement` and a child Ch32 visual model with
an `Animator` exists, select either the root or the visual model in the Hierarchy,
then run:

`Tools > Gardien Furtif > Player > 02 - Assign Connected Animator To Selected Player`

The tool assigns the generated controller to the visual Animator, disables root
motion, and adds `Ch32PlayerAnimationBridge` beside `PlayerMovement`.

## Gameplay integration

When a guard catches the player, call:

`Ch32PlayerAnimationBridge.SetCaptured(true)`

The bridge disables `PlayerMovement`, plays Kneeling Down, then holds Kneeling Idle.
Only call `SetCaptured(false)` when gameplay explicitly releases the player.

## Important limitations

- The Editor generator has to be executed in Unity; committing the scripts alone
  does not create the generated controller automatically.
- This step does not place the new Player in the `Office_Heist` scene.
- The guard AI must call `SetCaptured(true)` when its capture condition is met.
- The crouch animation clip is played separately from the CharacterController's
  physical crouch resizing; visual alignment must be checked in Play Mode.

## Configure the active scene Player

After the Ch32 Player prefab has been added to the `Office_Heist` Hierarchy,
run:

`Tools > Gardien Furtif > Player > 05 - Configure Ch32 Player For WASD + Animations`

This non-destructive scene setup:
- Assigns the generated connected Animator Controller and the Ch32 Humanoid Avatar.
- Repairs the PlayerMovement and Ch32 animation bridge references.
- Links PlayerMovement and PlayerCameraController to Main Camera.
- Disables the old root object named `Player` if it is active; it is not deleted.
- Disables root motion so CharacterController movement and Animator pose playback stay separate.

The Ch32 animation bridge reads `PlayerMovement.AnimationSpeed`, which reflects requested WASD movement speed. This avoids relying only on `CharacterController.velocity` when the character is pressed against a collider.

After running the menu item, test in Play Mode:
- WASD: Idle / Walk blend
- W + Left Shift: Run
- Left Ctrl: crouch
- WASD + Left Ctrl: crouched walk

This setup has to be run locally in the Unity Editor. A successful GitHub update alone does not confirm a successful Unity compile or Play Mode test.
