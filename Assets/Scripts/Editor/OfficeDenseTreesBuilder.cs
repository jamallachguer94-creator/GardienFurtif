#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GardienFurtif.EditorTools
{
    /// <summary>
    /// Adds a dense, low-cost tree belt around OfficeEnvironment_Generated.
    /// The office itself is never modified. Rebuild only replaces OfficeDenseTrees_Generated.
    /// </summary>
    public static class OfficeDenseTreesBuilder
    {
        private const string OfficeRootName = "OfficeEnvironment_Generated";
        private const string TreesRootName = "OfficeDenseTrees_Generated";
        private const string MaterialsFolder = "Assets/Materials/GeneratedOfficeNature";

        private const float NearRingOffset = 4.4f;
        private const float FarRingOffset = 8.6f;
        private const float NearRingSpacing = 3.9f;
        private const float FarRingSpacing = 4.5f;
        private const float EntranceClearHalfWidth = 6.0f;

        private static System.Random Randomizer = new System.Random(20261201);

        [MenuItem("Gardien Furtif/Environment/Add Dense Trees Around Office")]
        public static void BuildDenseTrees()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded)
            {
                EditorUtility.DisplayDialog("Dense Office Trees", "Open a scene before building the trees.", "OK");
                return;
            }

            GameObject officeRoot = FindSceneObject(scene, OfficeRootName);
            if (officeRoot == null)
            {
                EditorUtility.DisplayDialog(
                    "Office Environment Not Found",
                    "I could not find '" + OfficeRootName + "' in the active scene.\n\n" +
                    "Open the scene containing the generated office, then run this tool again.",
                    "OK");
                return;
            }

            if (!TryGetOfficeFloorBounds(officeRoot, out Bounds floorBounds))
            {
                EditorUtility.DisplayDialog(
                    "Office Floor Not Found",
                    "The office root exists, but I could not find its floor renderer.\n\n" +
                    "The tree builder has made no changes.",
                    "OK");
                return;
            }

            GameObject existingTrees = FindSceneObject(scene, TreesRootName);
            if (existingTrees != null)
            {
                bool replace = EditorUtility.DisplayDialog(
                    "Rebuild Dense Trees",
                    "A generated tree belt already exists. Replace only '" + TreesRootName + "'?\n\n" +
                    "The office, doors, player, guards and mission objects will not be changed.",
                    "Rebuild trees",
                    "Cancel");
                if (!replace) return;
                Undo.DestroyObjectImmediate(existingTrees);
            }

            EnsureMaterialsFolder();
            Material[] foliage = CreateFoliageMaterials();
            Material bark = GetOrCreateMaterial("Nature_TreeBark", new Color(0.25f, 0.14f, 0.075f), 0.05f);
            Material[] bushMaterials =
            {
                foliage[0],
                foliage[1],
                foliage[2]
            };

            Randomizer = new System.Random(20261201);

            GameObject treesRoot = new GameObject(TreesRootName);
            Undo.RegisterCreatedObjectUndo(treesRoot, "Build Dense Office Trees");
            treesRoot.transform.position = Vector3.zero;
            treesRoot.transform.rotation = Quaternion.identity;
            treesRoot.transform.localScale = Vector3.one;

            Transform nearRow = CreateGroup("Near Tree Belt", treesRoot.transform);
            Transform farRow = CreateGroup("Outer Tree Belt", treesRoot.transform);
            Transform understory = CreateGroup("Understory Bushes", treesRoot.transform);

            float groundY = floorBounds.max.y;

            List<Vector3> nearPositions = BuildRingPositions(floorBounds, NearRingOffset, NearRingSpacing);
            List<Vector3> farPositions = BuildRingPositions(floorBounds, FarRingOffset, FarRingSpacing);

            int treeIndex = 0;
            for (int i = 0; i < nearPositions.Count; i++)
            {
                treeIndex++;
                CreateTree(nearRow, "Tree_Near_" + treeIndex.ToString("00"),
                    new Vector3(nearPositions[i].x, groundY, nearPositions[i].z),
                    bark, foliage);
            }

            for (int i = 0; i < farPositions.Count; i++)
            {
                treeIndex++;
                CreateTree(farRow, "Tree_Outer_" + i.ToString("00"),
                    new Vector3(farPositions[i].x, groundY, farPositions[i].z),
                    bark, foliage);
            }

            int bushCount = Mathf.RoundToInt((nearPositions.Count + farPositions.Count) * 0.55f);
            for (int i = 0; i < bushCount; i++)
            {
                Vector3 basePosition;
                if (i % 2 == 0 && nearPositions.Count > 0)
                {
                    Vector3 source = nearPositions[Randomizer.Next(nearPositions.Count)];
                    basePosition = source + RandomOffset(1.3f, 2.2f);
                }
                else if (farPositions.Count > 0)
                {
                    Vector3 source = farPositions[Randomizer.Next(farPositions.Count)];
                    basePosition = source + RandomOffset(1.3f, 2.3f);
                }
                else
                {
                    continue;
                }

                if (IsInsideEntranceClearance(floorBounds, basePosition))
                    continue;

                CreateBush(understory, "Bush_" + i.ToString("00"),
                    new Vector3(basePosition.x, groundY, basePosition.z),
                    bushMaterials[Randomizer.Next(bushMaterials.Length)]);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = treesRoot;

            Debug.Log("[OfficeDenseTreesBuilder] Created " + treeIndex + " trees and " +
                      understory.childCount + " low-poly bushes around " + OfficeRootName +
                      ". Entrance clearance preserved. Office root left untouched.");

            EditorUtility.DisplayDialog(
                "Dense Trees Created",
                "The exterior tree belt is ready.\n\n" +
                "Trees: " + treeIndex + "\n" +
                "Bushes: " + understory.childCount + "\n\n" +
                "Two staggered rows were placed around the office. A wide opening was kept in front of the main entrance.\n\n" +
                "The office, player, guards and mission objects were not changed.\n\n" +
                "Save the scene with Ctrl+S. You can undo the whole tree build with Ctrl+Z.",
                "OK");
        }

        private static bool TryGetOfficeFloorBounds(GameObject officeRoot, out Bounds bounds)
        {
            Renderer[] renderers = officeRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                string objectName = renderers[i].gameObject.name;
                if (objectName.IndexOf("Main Floor", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bounds = renderers[i].bounds;
                    return bounds.size.x > 1f && bounds.size.z > 1f;
                }
            }

            bounds = new Bounds();
            return false;
        }

        private static List<Vector3> BuildRingPositions(Bounds office, float offset, float spacing)
        {
            float minX = office.min.x - offset;
            float maxX = office.max.x + offset;
            float minZ = office.min.z - offset;
            float maxZ = office.max.z + offset;

            List<Vector3> positions = new List<Vector3>();
            AddHorizontalEdge(positions, office, minX, maxX, minZ, spacing, true);
            AddHorizontalEdge(positions, office, minX, maxX, maxZ, spacing, false);
            AddVerticalEdge(positions, office, minZ, maxZ, minX, spacing, true);
            AddVerticalEdge(positions, office, minZ, maxZ, maxX, spacing, false);
            return positions;
        }

        private static void AddHorizontalEdge(
            List<Vector3> result, Bounds office, float minX, float maxX, float z, float spacing, bool south)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt((maxX - minX) / spacing));
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float x = Mathf.Lerp(minX, maxX, t);
                x += RandomRange(-0.65f, 0.65f);
                float zJitter = z + RandomRange(-0.85f, 0.85f);

                Vector3 position = new Vector3(x, 0f, zJitter);
                if (south && IsInsideEntranceClearance(office, position))
                    continue;
                result.Add(position);
            }
        }

        private static void AddVerticalEdge(
            List<Vector3> result, Bounds office, float minZ, float maxZ, float x, float spacing, bool west)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt((maxZ - minZ) / spacing));
            for (int i = 0; i < count; i++)
            {
                float t = (i + 0.5f) / count;
                float z = Mathf.Lerp(minZ, maxZ, t);
                z += RandomRange(-0.65f, 0.65f);
                float xJitter = x + RandomRange(-0.85f, 0.85f);
                result.Add(new Vector3(xJitter, 0f, z));
            }
        }

        private static bool IsInsideEntranceClearance(Bounds office, Vector3 position)
        {
            float entranceX = office.min.x + 5.0f;
            bool inFrontOfSouthWall = position.z < office.min.z - 2.0f;
            return inFrontOfSouthWall && Mathf.Abs(position.x - entranceX) < EntranceClearHalfWidth;
        }

        private static void CreateTree(Transform parent, string name, Vector3 position, Material bark, Material[] foliage)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent, false);
            tree.transform.position = position;
            float scale = RandomRange(0.88f, 1.22f);
            tree.transform.localScale = Vector3.one * scale;
            tree.transform.rotation = Quaternion.Euler(0f, RandomRange(0f, 360f), 0f);

            float trunkHeight = RandomRange(2.7f, 3.7f);
            float trunkRadius = RandomRange(0.18f, 0.27f);
            CreatePrimitivePart(tree.transform, "Trunk", PrimitiveType.Cylinder,
                new Vector3(0f, trunkHeight * 0.5f, 0f),
                new Vector3(trunkRadius * 2f, trunkHeight * 0.5f, trunkRadius * 2f), bark);

            // A single simple trunk collider stops the player walking through trees.
            // Foliage and bushes stay collider-free to keep the scene lightweight.
            CapsuleCollider trunkCollider = tree.AddComponent<CapsuleCollider>();
            trunkCollider.direction = 1;
            trunkCollider.center = new Vector3(0f, trunkHeight * 0.5f, 0f);
            trunkCollider.height = trunkHeight;
            trunkCollider.radius = trunkRadius * 0.9f;

            Material crownA = foliage[Randomizer.Next(foliage.Length)];
            Material crownB = foliage[Randomizer.Next(foliage.Length)];
            float crownRadius = RandomRange(1.55f, 1.95f);
            float crownHeight = RandomRange(1.45f, 1.95f);
            float crownY = trunkHeight + RandomRange(0.55f, 0.95f);

            CreatePrimitivePart(tree.transform, "Crown_Main", PrimitiveType.Sphere,
                new Vector3(0f, crownY, 0f),
                new Vector3(crownRadius * 2f, crownHeight * 2f, crownRadius * 2f), crownA);

            CreatePrimitivePart(tree.transform, "Crown_Left", PrimitiveType.Sphere,
                new Vector3(-crownRadius * 0.55f, crownY - 0.25f, crownRadius * 0.1f),
                new Vector3(crownRadius * 1.35f, crownHeight * 1.45f, crownRadius * 1.35f), crownB);

            CreatePrimitivePart(tree.transform, "Crown_Right", PrimitiveType.Sphere,
                new Vector3(crownRadius * 0.52f, crownY + 0.18f, -crownRadius * 0.12f),
                new Vector3(crownRadius * 1.28f, crownHeight * 1.30f, crownRadius * 1.28f),
                foliage[Randomizer.Next(foliage.Length)]);

            tree.isStatic = true;
        }

        private static void CreateBush(Transform parent, string name, Vector3 position, Material material)
        {
            GameObject bush = new GameObject(name);
            bush.transform.SetParent(parent, false);
            bush.transform.position = position;
            bush.transform.rotation = Quaternion.Euler(0f, RandomRange(0f, 360f), 0f);

            float width = RandomRange(0.85f, 1.35f);
            float height = RandomRange(0.55f, 0.9f);
            CreatePrimitivePart(bush.transform, "Bush_Mesh", PrimitiveType.Sphere,
                new Vector3(0f, height * 0.55f, 0f),
                new Vector3(width * 1.5f, height, width * 1.25f), material);
            bush.isStatic = true;
        }

        private static GameObject CreatePrimitivePart(
            Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = localScale;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;

            GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
            return part;
        }

        private static Vector3 RandomOffset(float minDistance, float maxDistance)
        {
            float angle = RandomRange(0f, Mathf.PI * 2f);
            float distance = RandomRange(minDistance, maxDistance);
            return new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
        }

        private static float RandomRange(float min, float max)
        {
            return min + (float)Randomizer.NextDouble() * (max - min);
        }

        private static Transform CreateGroup(string name, Transform parent)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            return group.transform;
        }

        private static void EnsureMaterialsFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "GeneratedOfficeNature");
        }

        private static Material[] CreateFoliageMaterials()
        {
            return new[]
            {
                GetOrCreateMaterial("Nature_Foliage_Dark", new Color(0.105f, 0.235f, 0.105f), 0.0f),
                GetOrCreateMaterial("Nature_Foliage_Mid", new Color(0.17f, 0.34f, 0.14f), 0.0f),
                GetOrCreateMaterial("Nature_Foliage_Light", new Color(0.27f, 0.40f, 0.16f), 0.0f)
            };
        }

        private static Material GetOrCreateMaterial(string name, Color color, float metallic)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("HDRP/Lit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null)
                    throw new InvalidOperationException("Unity could not find a supported shader for generated nature materials.");

                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject FindSceneObject(Scene scene, string objectName)
        {
            Transform[] all = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t.name != objectName) continue;
                if (!t.gameObject.scene.IsValid() || t.gameObject.scene != scene) continue;
                return t.gameObject;
            }
            return null;
        }
    }
}
#endif
