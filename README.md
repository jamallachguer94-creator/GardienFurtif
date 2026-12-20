<div align="center">

# GARDIEN FURTIF

### A Unity 6 stealth-heist game prototype

**Infiltrate. Stay unseen. Secure the objectives. Escape.**

## Gameplay Gallery

<table>
  <tr>
    <td width="50%">
      <a href="Videos/Screenshots/01-guard-patrol.webp">
        <img src="Videos/Screenshots/01-guard-patrol.webp" alt="Security guard patrolling an office corridor" width="100%">
      </a>
      <p align="center"><strong>01 · Guard Patrol</strong><br>NavMesh-based guard patrol inside the office.</p>
    </td>
    <td width="50%">
      <a href="Videos/Screenshots/02-mission-completed.webp">
        <img src="Videos/Screenshots/02-mission-completed.webp" alt="Mission completed results screen" width="100%">
      </a>
      <p align="center"><strong>02 · Mission Completed</strong><br>Mission results, required loot, and completion status.</p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <a href="Videos/Screenshots/03-night-infiltration.webp">
        <img src="Videos/Screenshots/03-night-infiltration.webp" alt="Player exploring the office exterior at night using a flashlight" width="100%">
      </a>
      <p align="center"><strong>03 · Night Infiltration</strong><br>Night environment and player flashlight.</p>
    </td>
    <td width="50%">
      <a href="Videos/Screenshots/04-loot-collection.webp">
        <img src="Videos/Screenshots/04-loot-collection.webp" alt="Mission control feedback after securing the PC Case" width="100%">
      </a>
      <p align="center"><strong>04 · Loot Collection</strong><br>Collecting a required mission item.</p>
    </td>
  </tr>
</table>

<p align="center">
  <strong>Gameplay Videos:</strong>
  <a href="Videos/Gardien-Furtif-Demo-1.mp4">Demo 1</a>
  ·
  <a href="Videos/Gardien-Furtif-Demo-2.mp4">Demo 2</a>
  ·
  <a href="Videos/Gardien-Furtif-Cover.png">Project Cover</a>
</p>

<p>
  <img src="https://img.shields.io/badge/Unity-6000.3.24f1-black?logo=unity" alt="Unity version">
  <img src="https://img.shields.io/badge/Language-C%23-239120?logo=csharp&logoColor=white" alt="C sharp">
  <img src="https://img.shields.io/badge/AI_Navigation-2.0.17-blue" alt="AI Navigation">
  <img src="https://img.shields.io/badge/Input_System-1.20.0-orange" alt="Input System">
  <img src="https://img.shields.io/badge/Project-Academic%20Prototype-lightgrey" alt="Academic prototype">
</p>

</div>

---

## Table of Contents

- [Overview](#overview)
- [Gameplay](#gameplay)
- [Main Features](#main-features)
- [Controls](#controls)
- [Technical Architecture](#technical-architecture)
- [Technology Stack](#technology-stack)
- [Required Third-Party Asset Packs](#required-third-party-asset-packs)
- [Getting Started](#getting-started)
- [Building the Project](#building-the-project)
- [Project Structure](#project-structure)
- [Testing Checklist](#testing-checklist)
- [Known Setup Notes](#known-setup-notes)
- [Team](#team)

## Overview

**Gardien Furtif** is a first-person / third-person stealth-heist game prototype developed with **C# and Unity 6.3 LTS**.

The player must infiltrate a guarded building, complete a set of mission objectives, avoid security guards, and reach the extraction point. The experience combines character movement, stealth mechanics, guard AI, interactive environments, objective tracking, and mission progression.

The project focuses on the implementation and integration of gameplay systems, especially AI navigation, perception, state-driven behaviour, player interaction, and objective management.

> **Project context:** C# and Unity academic project — ENSAM Casablanca, 2026–2027.

## Gameplay

The main gameplay loop is built around preparation, infiltration, objective collection, and escape:

1. Read the opening mission briefing.
2. Explore the building and avoid the security guards.
3. Find and collect the required mission objectives.
4. Collect optional loot for an additional challenge.
5. Reach the exit and complete the mission without being caught.

### Mission Objectives

The current story-loot setup contains the following items:

| Item | Role |
|---|---|
| **Open Book** | Main objective |
| **PC Case** | Required loot |
| **Projector** | Optional loot |
| **Water Dispenser** | Optional loot |

The optional items are not required for the main objective. The mission can be configured to require all loot before the exit becomes available.

## Main Features

### Player Controller

- Camera-relative character movement.
- Walking and sprinting.
- Stealth crouching with configurable movement behaviour.
- Smooth character rotation and movement acceleration.
- Grounding and stability support for stairs and slopes.
- CharacterController-based movement.

### Dual Camera System

- Third-person view as the default camera mode.
- First-person view toggle during gameplay.
- Mouse-look camera control.
- Player visual visibility is adjusted when switching camera modes.

### Stealth and Guard AI

The security guards use **NavMeshAgent** navigation and a finite state machine built with separate state classes.

The implemented guard states are:

| State | Behaviour |
|---|---|
| **Patrol** | Follows assigned patrol waypoints. |
| **Suspicious** | Reacts to a detected noise and turns toward its source. |
| **Chase** | Pursues the player's last known position when the player is detected. |
| **Search** | Investigates the last known position and nearby search points. |
| **Return** | Returns to patrol behaviour after the search sequence. |

The AI system also includes:

- **VisionSensor:** checks distance, viewing angle, and obstacle-aware line of sight. Sustained exposure builds visual awareness before a full chase begins.
- **HearingSensor:** receives noise events, checks their audible range, and attenuates sound through configurable environmental occluders.
- **NoiseSystem:** distributes noise events to listening AI components.
- **AlertManager:** shares a guard's reported player position with other guards.
- **GuardMissionFailBridge:** connects the guard's catch event to the mission failure system.

### Footstep and Noise System

Player movement generates noise events that can affect guard behaviour.

The default noise radii are configurable:

- Walking: 5 metres.
- Sprinting: 9 metres.
- Crouching: 1.5 metres.

The project also includes separate walking and running sounds for guards. Guard footsteps are audible only when the player and guard are on the same floor and within the configured distance (3 metres by default).

### Interactive Doors

- Approach a door and press **E** to interact.
- Open and close supported doors.
- The nearest available door is selected when interaction zones overlap.
- Guard AI includes door interaction support through the shared <code>IGuardOperableDoor</code> interface.

### Mission and Objective Systems

- Opening mission briefing.
- Main objective and required / optional loot tracking.
- Collectible items with configurable data and interaction prompts.
- World-space objective markers.
- Objective progress indicators and feedback messages.
- Exit requirements and mission completion / failure handling.
- Mission results UI.

### Player Flashlight

- Toggle the flashlight with **F**.
- In third-person mode, it follows the character's right-hand position when the hand reference is available.
- In first-person mode, it is positioned beside the active camera.
- The light beam follows the active camera direction.

### Day and Night

- Switch between day and night using **N**.
- An on-screen button is also available.
- The system transitions the selected directional light and ambient environment.
- Interior point lights remain enabled to preserve visibility inside the building.

## Controls

| Input | Action |
|---|---|
| **W / A / S / D** or **Arrow Keys** | Move |
| **Mouse Movement** | Look around |
| **Left Mouse Click** | Capture the cursor inside the game view |
| **Escape** | Release the cursor |
| **Left Shift** (hold) | Sprint |
| **Left Ctrl** (hold) | Crouch / move stealthily |
| **V** | Switch between third-person and first-person views |
| **E** | Interact with doors and collect mission items |
| **F** | Toggle the flashlight |
| **N** | Toggle day / night |
| **Space** or **Enter** | Continue the opening mission briefing |

**Camera:** The game starts in third-person mode. Press **V** to switch views.

**Day / Night:** Use **N** or the on-screen Day / Night button.

## Technical Architecture

The project is organized around separate gameplay systems:

| System | Main implementation |
|---|---|
| Player movement | <code>PlayerMovement</code> |
| Camera switching | <code>PlayerCameraController</code> |
| Flashlight | <code>PlayerFlashlight</code> |
| Day / night | <code>DayNightController</code> |
| Guard state machine | <code>GuardClassFSM</code>, <code>IState</code>, and individual state classes |
| Guard perception | <code>VisionSensor</code>, <code>HearingSensor</code> |
| AI communication | <code>NoiseSystem</code>, <code>AlertManager</code> |
| Guard mission integration | <code>GuardMissionFailBridge</code> |
| Guard door interaction | <code>GuardDoor</code>, <code>IGuardOperableDoor</code> |
| Mission progression | <code>MissionManager</code> |
| Objective interface | <code>MissionObjectiveTracker</code> |
| Collectible loot | <code>LootCollectible</code>, <code>LootManager</code> |

The AI state machine separates each guard behaviour into its own state class. Perception components provide information to the AI, while events are used to communicate noise, alerts, and mission-related changes.

## Technology Stack

| Technology | Usage |
|---|---|
| **Unity 6.3 LTS — 6000.3.24f1** | Game engine |
| **C#** | Gameplay and system programming |
| **AI Navigation 2.0.17** | NavMesh-based guard navigation |
| **Input System 1.20.0** | Input package included in the project |
| **Unity UI (uGUI) 2.0.0** | User interface |
| **TextMesh Pro** | UI text |
| **CharacterController** | Player locomotion |
| **NavMeshAgent** | Guard navigation |
| **Unity Events / C# Events** | Communication between gameplay systems |

Package dependencies are declared in <code>Packages/manifest.json</code>.

## Required Third-Party Asset Packs

The primary gameplay scene references third-party assets that are intentionally **not stored in this public repository**. A fresh clone must import the relevant packs through Unity Package Manager before opening the scene if you want the original props and zero missing-prefab references.

See [Required Asset Packs](Assets/ProjectDocumentation/RequiredAssetPacks.md) for the package links, expected import paths, and licensing notes.

| Pack | Publisher | Expected local folder | Status |
|---|---|---|---|
| [Office Pack - Free](https://assetstore.unity.com/packages/3d/props/interior/office-pack-free-258600) | nappin | `Assets/nappin/OfficeEssentialsPack/` | Confirmed source for the example missing office-prefab GUIDs listed in `LocalPrefabInventory.txt`. |
| [Free Open Building](https://assetstore.unity.com/packages/3d/environments/free-open-building-112907) | D Dr.Bean | `Assets/FreeOpenBuilding_1.1.2/` | Present in the local prefab inventory; the scene-specific references should be checked with the missing-prefab scanner. |
| [(FREE) Ground Textures](https://assetstore.unity.com/packages/2d/textures-materials/free-ground-textures-364358) | AspectStudio | `Assets/AspectStudios/FREE Ground Textures/` | Excluded texture/material pack; it is not listed in the prefab inventory and is not confirmed as a source of missing-prefab errors. |

**Important:** These packs currently appear as free on the Asset Store, but their product pages specify the Standard Unity Asset Store EULA. Free download does not mean the original source assets may be republished in a public Git repository. Each collaborator should obtain the pack through their own Unity account and import it from **Window → Package Manager → My Assets**. Do not commit the original prefabs, models, materials, or textures to this public repository unless the publisher provides explicit redistribution permission.

After importing a pack, preserve its original files and `.meta` files. Do not recreate the prefabs or generate new GUIDs: the scene references the original GUIDs.

To identify exactly which references remain unresolved in a fresh clone, close the gameplay scene and run **Tools → Gardien Furtif → Scan Missing Prefab GUIDs**. The tool writes `Assets/ProjectDocumentation/MissingPrefabReport.txt`, mapping captured Console GUIDs to the local inventory where possible.

## Getting Started

### Prerequisites

- Unity Hub.
- Unity Editor **6000.3.24f1**.
- A keyboard and mouse.
- Enough disk space for the project and its imported assets.

### Installation

1. Clone the repository:

   ~~~bash
   git clone https://github.com/jamallachguer94-creator/GardienFurtif.git
   ~~~

2. Open **Unity Hub**.
3. Select **Add project from disk** and choose the cloned <code>GardienFurtif</code> folder.
4. Open the project using **Unity 6000.3.24f1**.
5. Allow Unity to resolve packages, import assets, and compile scripts.
6. Open the integrated gameplay scene:

   <code>Assets/Scenes/Office_Heist_AI_Test.unity</code>

7. Press **Play** and use the controls listed above.

If Unity reports missing third-party assets, check the [Known Setup Notes](#known-setup-notes) section.

## Building the Project

Before creating a standalone build:

1. Open the project in Unity **6000.3.24f1**.
2. Open **File → Build Profiles** and verify that <code>Assets/Scenes/Office_Heist_AI_Test.unity</code> is enabled in the scene list.
3. Select the target platform.
4. Configure the platform settings and build the project.

The primary gameplay scene is included in <code>ProjectSettings/EditorBuildSettings.asset</code>. Always verify the Build Profiles scene list in the Editor before producing a release build. Opening a scene and pressing Play is separate from creating a standalone build.

## Project Structure

The main folders are organized as follows:

| Path | Purpose |
|---|---|
| <code>Assets/Scenes/</code> | Gameplay and test scenes |
| <code>Assets/Scripts/Player/</code> | Player movement, camera, flashlight, and player interaction |
| <code>Assets/Scripts/AI/</code> | Guard AI, navigation behaviour, and integration components |
| <code>Assets/Scripts/AI/Sensors/</code> | Vision and hearing sensors |
| <code>Assets/Scripts/AI/StatesClasses/</code> | Guard finite-state-machine implementation |
| <code>Assets/Scripts/Mission/</code> | Mission manager, objective tracking, loot, and mission UI |
| <code>Assets/Scripts/Editor/</code> and <code>Assets/Editor/</code> | Unity Editor setup and helper tools |
| <code>Assets/Prefabs/AI/</code> | Guard AI prefabs |
| <code>Assets/Audio/GuardFootsteps/</code> | Guard walking and running audio |
| <code>Assets/ProjectDocumentation/</code> | Project and AI integration notes |
| <code>Videos/</code> | Demonstration videos and project cover image |

## Testing Checklist

Use this checklist when validating the project in the Unity Editor. Items should be marked only after they have been tested on the current project version.

- [ ] Project opens with Unity <code>6000.3.24f1</code> and packages resolve.
- [x] The integrated gameplay scene opens without missing critical references. *(opens; ~25 missing prefab instances come from the excluded asset packs, see Known Setup Notes)*
- [ ] Player movement, sprinting, and crouching work as expected.
- [ ] Third-person and first-person camera switching works.
- [ ] Door interaction works using **E**.
- [ ] Required and optional mission items update the objective tracker correctly.
- [x] Guards follow their patrol routes using NavMesh.
- [ ] Guard vision respects distance, angle, and line-of-sight obstruction.
- [ ] Guard hearing reacts only to noise events within the configured radius.
- [x] Guard alerts can be shared with other guards.
- [x] Being caught triggers the mission failure flow.
- [ ] The flashlight can be toggled using **F**.
- [ ] Day / Night can be changed using **N** and the UI button.
- [ ] The mission completion and exit requirements behave correctly.
- [x] The Unity Console has been checked for errors and relevant warnings. *(no script errors in the run below)*

### Last verified run

Checked in the Unity Editor (6000.3.28f1, a newer patch than the project's 6000.3.24f1) with `Office_Heist_AI_Test`: the project compiled with 0 errors. In Play Mode all four guards started on their routes. With the player placed in front of Guard_1, the log showed one `Patrol -> Suspicious -> Chase` sequence, a single alert that sent the other three guards to `Search`, and a catch that failed the mission.

Second run (20 December 2026), with the three asset packs imported (0 missing prefabs, 0 Console errors or warnings on load):
- Full mission: entered through the main entrance, took the dossier and all 3 loot items, reached the exit. Result: 3/3 loot, $950/$950, 100%, three stars. Replay reset the mission, and a guard then caught the player again.
- Guard vision is blocked by walls. Hearing: walking is heard at 3.5 m, crouching only within about 1.5 m, and walls muffle sound.
- Guards walk between rooms and floors through doors (NavMesh links added at start by `GuardDoor`); a guard went from the ground floor to the dossier room in under 25 s.
- Windows standalone build: built (288 MB) and ran, with no errors in `Player.log`.
- Not checked by hand: movement and camera feel with keyboard and mouse.

## Running the Project Audit

In the Unity Editor, open **Tools → Gardien Furtif → Run Project Audit**. The read-only audit inspects the primary gameplay scene, Build Settings, missing script references, key player and mission components, guard-controller combinations, patrol assignments, and available NavMesh data. It does not save or modify scene objects.

The audit is a preflight check, not a substitute for Play Mode testing or a standalone build.

## Known Setup Notes

- The project targets Unity **6000.3.24f1**. Using a different Editor version may trigger package or serialization changes.
- Some third-party asset-pack folders are intentionally excluded from Git. If environment models, materials, or textures are missing after cloning, install the corresponding asset packs separately and let Unity reimport them.
- The primary gameplay scene is enabled in <code>ProjectSettings/EditorBuildSettings.asset</code>. Confirm the scene list in Build Profiles before release builds.
- A successful project import does not replace a Play Mode test. Validate guard perception, navigation, mission progression, and the Unity Console before presenting or distributing a build.

## Team

| Contributor | Responsibilities |
|---|---|
| **Jamal Lachguer** | Player gameplay, mission systems, office environment, and project integration |
| **Miloud Oujakka** | Guard AI, patrol behaviour, and AI implementation |

---

<div align="center">

**Gardien Furtif**  
*Unity 6.3 · C# · Stealth AI · Gameplay Systems*

</div>
