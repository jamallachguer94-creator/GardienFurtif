#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Safe, reversible exterior-ground builder and building inspector.
/// It never edits the FOB_LOD prefab or any third-party source asset.
/// </summary>
public static class OfficeGroundAndInspectionTool
{
    private const string BuildingName = "FOB_LOD";
    private const string GeneratedRootName = "OfficeEnvironment_Generated";
    private const string GroundName = "Grass_Ground";
    private const string GroundMaterialFolder = "Assets/Materials/GeneratedEnvironment";
    private const string GroundMaterialPath = GroundMaterialFolder + "/M_Office_Grass.mat";
    private const string ReportFolder = "Assets/ProjectDocumentation";
    private const string ReportPath = ReportFolder + "/BuildingGeometryReport.txt";
    private const string PreferredGrassMaterialPath =
        "Assets/AspectStudios/FREE Ground Textures/Materials/Grass/Grass1.mat";

    private sealed class HorizontalSurfaceInfo
    {
        public float Height;
        public int Triangles;
        public float Area;
        public Vector2 Min;
        public Vector2 Max;

        public HorizontalSurfaceInfo(float height, Vector3 point)
        {
            Height = height;
            Min = new Vector2(point.x, point.z);
            Max = Min;
        }

        public void Add(Vector3 a, Vector3 b, Vector3 c, float area)
        {
            Triangles++;
            Area += area;
            Min = Vector2.Min(Min, new Vector2(Mathf.Min(a.x, Mathf.Min(b.x, c.x)),
                                               Mathf.Min(a.z, Mathf.Min(b.z, c.z))));
            Max = Vector2.Max(Max, new Vector2(Mathf.Max(a.x, Mathf.Max(b.x, c.x)),
                                               Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
        }
    }

    [MenuItem("Tools/Gardien Furtif/Environment/01 - Build Grass Ground + Analyze Building")]
    public static void BuildGroundAndAnalyze()
    {
        GameObject building = GameObject.Find(BuildingName);
        if (building == null)
        {
            EditorUtility.DisplayDialog("Office Environment",
                "Could not find '" + BuildingName + "' in the active scene. Place the building prefab first.",
                "OK");
            return;
        }

        Bounds buildingBounds;
        if (!TryGetCombinedBounds(building, out buildingBounds))
        {
            EditorUtility.DisplayDialog("Office Environment",
                "No usable Renderer bounds were found under '" + BuildingName + "'. No changes were made.",
                "OK");
            return;
        }

        Material grass = GetOrCreateGroundMaterial(groundWidth, groundDepth);
        if (grass == null)
        {
            EditorUtility.DisplayDialog("Office Environment",
                "Could not create the ground material. Check that Grass1 exists at:\n" +
                PreferredGrassMaterialPath + "\n\nNo ground was created.",
                "OK");
            return;
        }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Safe Office Grass Ground");

        GameObject generatedRoot = GameObject.Find(GeneratedRootName);
        if (generatedRoot == null)
        {
            generatedRoot = new GameObject(GeneratedRootName);
            Undo.RegisterCreatedObjectUndo(generatedRoot, "Create Office Environment Root");
        }

        Transform oldGround = generatedRoot.transform.Find(GroundName);
        if (oldGround != null)
            Undo.DestroyObjectImmediate(oldGround.gameObject);

        float margin = Mathf.Max(6f, Mathf.Max(buildingBounds.size.x, buildingBounds.size.z) * 0.25f);
        float groundWidth = Mathf.Max(20f, buildingBounds.size.x + margin * 2f);
        float groundDepth = Mathf.Max(20f, buildingBounds.size.z + margin * 2f);
        float groundY = buildingBounds.min.y - 0.04f;

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = GroundName;
        Undo.RegisterCreatedObjectUndo(ground, "Create Office Grass Ground");
        ground.transform.SetParent(generatedRoot.transform, false);
        ground.transform.position = new Vector3(buildingBounds.center.x, groundY, buildingBounds.center.z);
        ground.transform.rotation = Quaternion.identity;
        ground.transform.localScale = new Vector3(groundWidth / 10f, 1f, groundDepth / 10f);

        MeshRenderer meshRenderer = ground.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
            meshRenderer.sharedMaterial = grass;

        GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);
        EditorUtility.SetDirty(generatedRoot);
        EditorUtility.SetDirty(ground);

        string report = CreateBuildingReport(building, buildingBounds, groundWidth, groundDepth, groundY);
        Directory.CreateDirectory(ReportFolder);
        File.WriteAllText(ReportPath, report, new UTF8Encoding(false));
        AssetDatabase.Refresh();

        EditorSceneManager.MarkSceneDirty(building.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = ground;

        Debug.Log("[OfficeGroundAndInspectionTool] Ground created. Building bounds: " +
                  buildingBounds.size.ToString("F2") + ". Report: " + ReportPath);

        EditorUtility.DisplayDialog("Office Ground Created",
            "A separate grass ground was created under '" + GeneratedRootName + "'.\n\n" +
            "Building size: " + buildingBounds.size.ToString("F2") + "\n" +
            "Ground size: " + groundWidth.ToString("F2") + " x " + groundDepth.ToString("F2") + "\n\n" +
            "A geometry report was saved to:\n" + ReportPath + "\n\n" +
            "The original building prefab and third-party materials were not modified.",
            "OK");
        EditorUtility.RevealInFinder(ReportPath);
    }

    [MenuItem("Tools/Gardien Furtif/Environment/02 - Analyze Building Only")]
    public static void AnalyzeBuildingOnly()
    {
        GameObject building = GameObject.Find(BuildingName);
        if (building == null)
        {
            EditorUtility.DisplayDialog("Office Environment",
                "Could not find '" + BuildingName + "' in the active scene.", "OK");
            return;
        }

        Bounds bounds;
        if (!TryGetCombinedBounds(building, out bounds))
        {
            EditorUtility.DisplayDialog("Office Environment",
                "No usable Renderer bounds were found. No changes were made.", "OK");
            return;
        }

        Directory.CreateDirectory(ReportFolder);
        File.WriteAllText(ReportPath, CreateBuildingReport(building, bounds, 0f, 0f, bounds.min.y),
            new UTF8Encoding(false));
        AssetDatabase.Refresh();
        EditorUtility.RevealInFinder(ReportPath);
        EditorUtility.DisplayDialog("Building Analysis Complete",
            "Building geometry report saved to:\n" + ReportPath, "OK");
    }

    [MenuItem("Tools/Gardien Furtif/Environment/03 - Remove Generated Grass Ground")]
    public static void RemoveGeneratedGround()
    {
        GameObject generatedRoot = GameObject.Find(GeneratedRootName);
        if (generatedRoot == null)
        {
            EditorUtility.DisplayDialog("Office Environment",
                "No generated environment root was found.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Remove Generated Ground",
            "This removes only '" + GeneratedRootName + "' created by this tool. " +
            "The original building prefab and imported assets will not be changed.",
            "Remove Generated Ground", "Cancel"))
            return;

        Undo.DestroyObjectImmediate(generatedRoot);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static bool TryGetCombinedBounds(GameObject root, out Bounds result)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool hasBounds = false;
        result = new Bounds(root.transform.position, Vector3.zero);

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Bounds b = r.bounds;
            if (b.size.sqrMagnitude < 0.000001f) continue;

            if (!hasBounds)
            {
                result = b;
                hasBounds = true;
            }
            else
            {
                result.Encapsulate(b);
            }
        }

        return hasBounds;
    }

    private static Material GetOrCreateGroundMaterial(float groundWidth, float groundDepth)
    {
        EnsureFolder("Assets/Materials");
        EnsureFolder(GroundMaterialFolder);

        Material existing = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
        Vector2 textureTiling = new Vector2(Mathf.Max(1f, groundWidth / 4f), Mathf.Max(1f, groundDepth / 4f));
        if (existing != null)
        {
            existing.SetTextureScale("_MainTex", textureTiling);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }

        Material source = AssetDatabase.LoadAssetAtPath<Material>(PreferredGrassMaterialPath);
        if (source == null)
        {
            string[] guids = AssetDatabase.FindAssets("Grass1 t:Material", new[] { "Assets/AspectStudios" });
            if (guids.Length > 0)
                source = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        Shader standard = Shader.Find("Standard");
        if (standard == null)
        {
            Debug.LogError("[OfficeGroundAndInspectionTool] Standard shader is not available.");
            return null;
        }

        Material copy = source != null ? new Material(source) : new Material(standard);
        copy.name = "M_Office_Grass";
        copy.shader = standard;

        if (source != null)
        {
            Texture mainTexture = source.mainTexture;
            if (mainTexture != null)
                copy.SetTexture("_MainTex", mainTexture);

            if (source.HasProperty("_Color"))
                copy.SetColor("_Color", source.GetColor("_Color"));
            else
                copy.SetColor("_Color", Color.white);

            if (source.HasProperty("_MainTex"))
                copy.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));

            if (source.HasProperty("_BumpMap"))
            {
                Texture normal = source.GetTexture("_BumpMap");
                if (normal != null)
                {
                    copy.SetTexture("_BumpMap", normal);
                    copy.EnableKeyword("_NORMALMAP");
                }
            }
        }
        else
        {
            copy.SetColor("_Color", new Color(0.42f, 0.48f, 0.30f, 1f));
            Debug.LogWarning("[OfficeGroundAndInspectionTool] Grass1 was not found. A temporary natural-green Standard material was created.");
        }

        copy.SetTextureScale("_MainTex", textureTiling);
        copy.SetFloat("_Metallic", 0f);
        copy.SetFloat("_Glossiness", 0.08f);
        AssetDatabase.CreateAsset(copy, GroundMaterialPath);
        AssetDatabase.SaveAssets();
        return copy;
    }

    private static string CreateBuildingReport(GameObject building, Bounds bounds,
        float groundWidth, float groundDepth, float groundY)
    {
        StringBuilder sb = new StringBuilder(16000);
        sb.AppendLine("GARDIEN FURTIF - BUILDING GEOMETRY REPORT");
        sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("Scene: " + building.scene.name);
        sb.AppendLine("Building object: " + building.name);
        sb.AppendLine();
        sb.AppendLine("OVERALL BUILDING BOUNDS (world units)");
        sb.AppendLine("Center: " + bounds.center.ToString("F3"));
        sb.AppendLine("Size: " + bounds.size.ToString("F3"));
        sb.AppendLine("Min: " + bounds.min.ToString("F3"));
        sb.AppendLine("Max: " + bounds.max.ToString("F3"));
        if (groundWidth > 0f)
        {
            sb.AppendLine();
            sb.AppendLine("GENERATED GROUND");
            sb.AppendLine("Size X/Z: " + groundWidth.ToString("F3") + " / " + groundDepth.ToString("F3"));
            sb.AppendLine("Y: " + groundY.ToString("F3"));
        }

        sb.AppendLine();
        sb.AppendLine("RENDERER / MESH HIERARCHY");
        Renderer[] renderers = building.GetComponentsInChildren<Renderer>(true);
        int totalTriangles = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            int triangles = mf != null && mf.sharedMesh != null ? mf.sharedMesh.triangles.Length / 3 : 0;
            totalTriangles += triangles;
            sb.AppendLine(GetRelativePath(building.transform, r.transform) +
                " | Renderer=" + r.GetType().Name +
                " | Mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "n/a") +
                " | Tris=" + triangles +
                " | Center=" + r.bounds.center.ToString("F2") +
                " | Size=" + r.bounds.size.ToString("F2") +
                " | Active=" + r.gameObject.activeInHierarchy);
        }
        sb.AppendLine("Renderer count: " + renderers.Length);
        sb.AppendLine("MeshFilter triangle total (renderer-linked): " + totalTriangles);

        sb.AppendLine();
        sb.AppendLine("HIERARCHY NAMES AND LOCAL TRANSFORMS");
        Transform[] allTransforms = building.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            sb.AppendLine(GetRelativePath(building.transform, t) +
                " | Pos=" + t.localPosition.ToString("F2") +
                " | Rot=" + t.localEulerAngles.ToString("F1") +
                " | Scale=" + t.localScale.ToString("F2"));
        }

        sb.AppendLine();
        sb.AppendLine("HORIZONTAL MESH SURFACES - candidate floors / ceilings");
        Dictionary<int, HorizontalSurfaceInfo> surfaces = CollectHorizontalSurfaces(building);
        List<int> keys = new List<int>(surfaces.Keys);
        keys.Sort();
        for (int i = 0; i < keys.Count; i++)
        {
            HorizontalSurfaceInfo info = surfaces[keys[i]];
            if (info.Area < 0.15f) continue;
            sb.AppendLine("Y~" + info.Height.ToString("F2") +
                " | Triangles=" + info.Triangles +
                " | Area=" + info.Area.ToString("F2") +
                " | X=" + info.Min.x.ToString("F2") + ".." + info.Max.x.ToString("F2") +
                " | Z=" + info.Min.y.ToString("F2") + ".." + info.Max.y.ToString("F2"));
        }

        sb.AppendLine();
        sb.AppendLine("POSSIBLE EXISTING ROOM / FURNITURE NAMES");
        for (int i = 0; i < allTransforms.Length; i++)
        {
            string n = allTransforms[i].name.ToLowerInvariant();
            if (n.Contains("room") || n.Contains("floor") || n.Contains("apt") ||
                n.Contains("apartment") || n.Contains("kitchen") || n.Contains("bed") ||
                n.Contains("bath") || n.Contains("living") || n.Contains("table") ||
                n.Contains("chair") || n.Contains("sofa") || n.Contains("cabinet"))
                sb.AppendLine(GetRelativePath(building.transform, allTransforms[i]));
        }

        sb.AppendLine();
        sb.AppendLine("NOTES");
        sb.AppendLine("- This report reads the local imported prefab instance only.");
        sb.AppendLine("- No third-party source assets are copied or modified by this tool.");
        sb.AppendLine("- Furniture placement must be based on verified room/floor geometry.");
        return sb.ToString();
    }

    private static Dictionary<int, HorizontalSurfaceInfo> CollectHorizontalSurfaces(GameObject root)
    {
        Dictionary<int, HorizontalSurfaceInfo> result = new Dictionary<int, HorizontalSurfaceInfo>();
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);

        for (int f = 0; f < filters.Length; f++)
        {
            MeshFilter filter = filters[f];
            if (filter == null || filter.sharedMesh == null) continue;

            Mesh mesh = filter.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            int[] triangles;
            try { triangles = mesh.triangles; }
            catch { continue; }

            Vector3[] worldVertices = new Vector3[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
                worldVertices[v] = filter.transform.TransformPoint(vertices[v]);

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int ia = triangles[i], ib = triangles[i + 1], ic = triangles[i + 2];
                if (ia < 0 || ib < 0 || ic < 0 ||
                    ia >= worldVertices.Length || ib >= worldVertices.Length || ic >= worldVertices.Length)
                    continue;

                Vector3 a = worldVertices[ia];
                Vector3 b = worldVertices[ib];
                Vector3 c = worldVertices[ic];
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float doubleArea = cross.magnitude;
                if (doubleArea < 0.0001f) continue;

                Vector3 normal = cross / doubleArea;
                if (Mathf.Abs(normal.y) < 0.92f) continue;

                float area = doubleArea * 0.5f;
                float y = (a.y + b.y + c.y) / 3f;
                int key = Mathf.RoundToInt(y * 4f);

                HorizontalSurfaceInfo info;
                if (!result.TryGetValue(key, out info))
                {
                    info = new HorizontalSurfaceInfo(key / 4f, a);
                    result.Add(key, info);
                }
                info.Add(a, b, c, area);
            }
        }

        return result;
    }

    private static string GetRelativePath(Transform root, Transform target)
    {
        if (target == root) return root.name;
        string path = target.name;
        Transform current = target.parent;
        while (current != null && current != root)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }
        return root.name + "/" + path;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace("\\", "/");
        string folder = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder);
    }
}
#endif
