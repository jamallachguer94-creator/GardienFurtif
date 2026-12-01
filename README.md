# Gardien Furtif

**Gardien Furtif** is a first-person / third-person stealth-heist game prototype built with **Unity 6.3 LTS**. The player infiltrates a multi-level office, collects mission objectives, avoids security guards, and reaches the extraction point.

The project combines player movement, camera switching, interactive doors, mission objectives, guard AI, a flashlight, and a day/night system.

## Gameplay

The current integrated gameplay scene is:

`Assets/Scenes/Office_Heist_AI_Test.unity`

Open this scene in Unity and press **Play** to test the integrated gameplay.

## Video demonstrations

The project demonstration videos are stored in the repository's root-level `Videos/` folder (outside Unity's `Assets` folder).

- [Gameplay demonstration 1](Videos/Gardien-Furtif-Demo-1.mp4)
- [Gameplay demonstration 2](Videos/Gardien-Furtif-Demo-2.mp4)
- [Project cover image](Videos/Gardien-Furtif-Cover.png)

## Mission objectives

The current story-loot setup uses four original office props:

| Item | Objective type |
| --- | --- |
| **Open Book** | Main objective |
| **PC Case** | Required loot |
| **Water Dispenser** | Optional loot |
| **Projector** | Optional loot |

Approach an item until its interaction prompt appears, press **E** to collect it, then complete the required objectives and reach the exit.

Optional loot is not required to complete the main objective, but it is part of the heist challenge.

## Controls

| Input | Action |
| --- | --- |
| **W / A / S / D** or **Arrow keys** | Move |
| **Mouse movement** | Look around / rotate the camera |
| **Left mouse click** | Capture the mouse while looking around (click inside the game view) |
| **Escape** | Release the mouse cursor |
| **Left Shift** (hold) | Sprint |
| **Left Ctrl** (hold) | Crouch / move stealthily |
| **V** | Switch between Third Person and First Person |
| **E** | Interact with doors (open / close) and collect mission loot |
| **F** | Toggle the player's flashlight |
| **N** | Switch between Day and Night |
| **Space** or **Enter** | Continue the opening mission briefing |

**Camera note:** The game starts in Third Person. Press **V** at any time to switch to First Person, and press it again to return to Third Person.

**Day/Night note:** You can press **N** or use the on-screen Day/Night button.

## Main features

- **Player controller:** camera-relative movement, walking, sprinting, crouching, smooth character rotation, and stair / slope handling.
- **Camera system:** Third-Person and First-Person views with mouse-look.
- **Interactive doors:** approach a door and use **E** to open or close it.
- **Mission system:** opening briefing, objective tracking, loot collection, interaction prompts, and mission completion / failure flow.
- **Guard AI:** security guards follow patrol routes and use their detection behaviours. Being caught can fail the mission.
- **Player flashlight:** toggle with **F**; it follows the camera in First Person and the character's right hand in Third Person.
- **Day/Night system:** switch with **N** or the on-screen button.
- **Guard footsteps:** separate walking and running sounds. Footsteps are audible only when a guard is on the same floor and within **3 metres** of the player.

## Requirements

- **Unity Editor:** 6000.3.24f1 (Unity 6.3 LTS).
- Keyboard and mouse.
- Required Unity packages should be allowed to import when the project is first opened.

Some third-party asset-pack folders are intentionally excluded from Git version control. If you clone the project on another computer and some environment models, materials, or textures are missing, install the corresponding asset packs separately and let Unity reimport the project.

## Open and run the project

1. Clone this repository:
   `https://github.com/jamallachguer94-creator/GardienFurtif.git`
2. Open the project with Unity **6000.3.24f1** from Unity Hub.
3. Wait for the initial asset import and script compilation to finish.
4. Open `Assets/Scenes/Office_Heist_AI_Test.unity`.
5. Press **Play** and use the controls above.

### Creating a standalone build

Before building an executable, add the intended gameplay scene to the Unity **Build Profiles** scene list. The repository currently has no scenes preselected in its build configuration.

## Project structure

| Folder | Purpose |
| --- | --- |
| `Assets/Scenes/` | Office gameplay and test scenes |
| `Assets/Scripts/Player/` | Player movement, camera, flashlight, and door interaction |
| `Assets/Scripts/Mission/` | Mission manager, objectives, pickups, and mission UI |
| `Assets/Scripts/AI/` | Guard AI, patrol routes, sensors, and guard interaction |
| `Assets/Scripts/Editor/` | Unity Editor setup and helper tools |
| `Assets/Audio/GuardFootsteps/` | Guard walking and running MP3 clips |
| `Videos/` | Project demonstrations and cover image (kept outside Unity Assets) |

## Contributors

- **Jamal Lachguer** — player gameplay, mission systems, office environment, and project integration.
- **Miloud Oujakka** — guard AI and patrol behaviour.

---

*Gardien Furtif — Unity stealth-heist project.*
