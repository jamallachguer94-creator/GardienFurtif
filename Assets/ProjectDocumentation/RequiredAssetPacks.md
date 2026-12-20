# Required Asset Packs — Gardien Furtif

Last checked: 20 December 2026.

## Why a fresh clone can show missing prefabs

The scene `Assets/Scenes/Office_Heist_AI_Test.unity` references prefab GUIDs that belong to locally installed third-party packages. The project intentionally excludes the source package folders from Git. A clone that has not imported those packs cannot resolve their prefab GUIDs.

`Assets/ProjectDocumentation/LocalPrefabInventory.txt` is a text-only inventory generated from a machine where the packs were installed. It lists 54 prefab entries from Office Pack - Free and 31 from Free Open Building. It is an inventory of available package prefabs, not a scene-specific list of all missing references.

## Packs identified in the repository

### 1. Office Pack - Free — nappin

- Unity Asset Store: https://assetstore.unity.com/packages/3d/props/interior/office-pack-free-258600
- Publisher documentation: https://nappin.dev/details/officeEssentialsPack.html
- Local import path: `Assets/nappin/OfficeEssentialsPack/`
- Expected prefabs include office desks, chairs, computers, books, printers, lights, shelves, plants, and other office props.
- Confirmed example GUID mappings from the local inventory:

| Prefab | GUID |
|---|---|
| (Prb)OfficeChair | `3713613c4ffcd6945900432c53af79b8` |
| (Prb)VendingMachine | `5fab3d9a08a16ed429bbc510962997d8` |
| (Prb)PC | `a5ac041b79f79364ca8481b503332787` |
| (Prb)BookPile2 | `009ac3bc89a8c994aaa64e90fed60ab2` |

The example GUIDs above match entries in the local inventory under this pack. The inventory contains 54 prefab entries for this pack; not all 54 should be assumed to occur in the gameplay scene.

**License:** The Asset Store product page currently labels this pack FREE and specifies the Standard Unity Asset Store EULA. Do not place the original package files in this public Git repository. Each collaborator should add the asset to their own Unity account and import it through Package Manager → My Assets.

### 2. Free Open Building — D Dr.Bean

- Unity Asset Store: https://assetstore.unity.com/packages/3d/environments/free-open-building-112907
- Local import path: `Assets/FreeOpenBuilding_1.1.2/`
- The local inventory lists 31 prefab entries, including building, doors, windows, and interior props.

**License:** The Asset Store product page currently labels this pack FREE and specifies the Standard Unity Asset Store EULA. Do not commit the original package files to this public repository. Each collaborator should acquire the pack through their own Unity account and import it through Package Manager → My Assets.

The repository inventory proves this pack was installed on the machine that generated the inventory. It does not by itself prove that every listed prefab is referenced by `Office_Heist_AI_Test.unity`; use the scanner to identify actual scene references.

### 3. (FREE) Ground Textures — AspectStudio

- Unity Asset Store: https://assetstore.unity.com/packages/2d/textures-materials/free-ground-textures-364358
- Local import path: `Assets/AspectStudios/FREE Ground Textures/`
- This is a textures/materials pack, not a prefab pack, and it is not represented in `LocalPrefabInventory.txt`.

**License:** The Asset Store product page currently labels this pack FREE and specifies the Standard Unity Asset Store EULA. Do not commit the original texture or material source files to this public repository without express redistribution permission. Import it through Package Manager → My Assets if the project uses its materials.

## License and repository policy

The Unity Asset Store EULA licenses assets rather than selling them. The standard terms allow licensed assets to be incorporated into a larger original digital product, but do not provide a general right to republish the raw source assets as independently extractable files. A public Unity project repository containing the original prefabs, models, materials, and textures would expose those source assets separately.

Making this repository private does not automatically transfer or extend an Asset Store license to teammates. Section 2.4 of the standard EULA says a person using an asset must have their own license, subject to the stated multi-entity exception.

Therefore this repository uses the documentation approach:
- Keep the third-party package folders excluded by `.gitignore`.
- Do not upload original package source files or their original prefab assets.
- Give each collaborator the exact Asset Store links above.
- Each collaborator imports the packs from their own Unity account before opening the gameplay scene.
- Preserve original `.meta` files and GUIDs locally; do not regenerate or rename package assets.

## Fresh-clone setup

1. Clone the repository.
2. Open the project with Unity `6000.3.24f1`.
3. In Unity, open **Window → Package Manager** and select **My Assets**.
4. Find each required pack above, download it, and import it.
5. Verify that the imported package folders match the expected paths in this document.
6. Open `Assets/Scenes/Office_Heist_AI_Test.unity`.
7. Check the Console. If Unity still reports missing prefabs, close the scene and run **Tools → Gardien Furtif → Scan Missing Prefab GUIDs**.
8. Inspect `Assets/ProjectDocumentation/MissingPrefabReport.txt` to see the exact GUIDs captured during scene loading and their matching local inventory paths.

### After importing

- **Pink ground:** the (FREE) Ground Textures pack ships URP/Lit materials, but this project uses the Built-in render pipeline. `Assets/Editor/UrpMaterialToBuiltInConverter.cs` converts them to the Standard shader automatically after the import (or run **Tools → Gardien Furtif → Fix Pink URP Materials (Built-in)**). It keeps the albedo, normal map, colour, smoothness and tiling.
- **"BoxCollider does not support negative scale" warnings:** the Free Open Building prefab has 132 mirrored box colliders. Run **Tools → Gardien Furtif → Diagnostics → 01 - Repair Negative-Scale BoxColliders** once and save the scene. It is only a warning; gameplay is unaffected.

A clone without the required package imports is not expected to open the original scene with zero missing-prefab messages. To remove that dependency entirely, the project would need a separate scene revision that replaces each third-party prefab instance with original or appropriately licensed stand-ins; that change must be performed and visually tested in the Unity Editor.
