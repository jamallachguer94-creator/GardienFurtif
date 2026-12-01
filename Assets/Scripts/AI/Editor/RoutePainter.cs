using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Click in the Scene view to add waypoints to a route, placed on the NavMesh of the chosen floor.
public class RoutePainter : EditorWindow
{
    private bool painting;
    private float floorY;
    private float tolerance = 0.8f;
    private Transform route;
    private readonly List<Vector2> floors = new List<Vector2>(); // x = height, y = floor area (m2)

    [MenuItem("Tools/Guard AI/Route Painter")]
    private static void Open() { GetWindow<RoutePainter>("Route Painter"); }

    private void OnEnable()  { SceneView.duringSceneGui += OnSceneGUI; }
    private void OnDisable() { SceneView.duringSceneGui -= OnSceneGUI; }

    private void OnGUI()
    {
        if (GUILayout.Button("1. Use the selected object as target route"))
            route = Selection.activeTransform;
        EditorGUILayout.LabelField("Target route", route != null ? route.name : "(none)");

        if (GUILayout.Button("2. Detect floors"))
            DetectFloors();
        foreach (Vector2 f in floors)
            if (GUILayout.Button($"Floor at height {f.x:F2} m   ({f.y:F0} m2)"))
                floorY = f.x;

        floorY = EditorGUILayout.FloatField("Chosen floor height (Y)", floorY);
        tolerance = EditorGUILayout.Slider("Tolerance (m)", tolerance, 0.2f, 1.5f);

        bool was = painting;
        painting = EditorGUILayout.Toggle("3. Paint mode (click in Scene view)", painting);
        if (was != painting) SceneView.RepaintAll();

        EditorGUILayout.Space();
        if (GUILayout.Button("Delete all waypoints of the target route"))
        {
            if (route != null && EditorUtility.DisplayDialog("Delete waypoints",
                $"Delete all children of {route.name}?", "Delete", "Cancel"))
            {
                for (int i = route.childCount - 1; i >= 0; i--)
                    Undo.DestroyObjectImmediate(route.GetChild(i).gameObject);
            }
        }
    }

    private void DetectFloors()
    {
        floors.Clear();
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        var bins = new SortedDictionary<int, float>();
        for (int i = 0; i + 2 < tri.indices.Length; i += 3)
        {
            Vector3 a = tri.vertices[tri.indices[i]];
            Vector3 b = tri.vertices[tri.indices[i + 1]];
            Vector3 c = tri.vertices[tri.indices[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            float area = n.magnitude * 0.5f;
            if (area < 0.0001f || Mathf.Abs(n.normalized.y) < 0.98f) continue;
            int bin = Mathf.RoundToInt(((a.y + b.y + c.y) / 3f) / 0.2f);
            bins[bin] = (bins.TryGetValue(bin, out float s) ? s : 0f) + area;
        }

        int last = int.MinValue;
        float sumArea = 0f, sumY = 0f;
        void Flush()
        {
            if (sumArea > 8f) floors.Add(new Vector2(sumY / sumArea, sumArea));
            sumArea = 0f; sumY = 0f;
        }
        foreach (var kv in bins)
        {
            if (kv.Value < 2f) continue; // ignore stair treads and small bits
            if (last != int.MinValue && kv.Key - last > 1) Flush();
            sumArea += kv.Value;
            sumY += kv.Key * 0.2f * kv.Value;
            last = kv.Key;
        }
        Flush();
    }

    private void OnSceneGUI(SceneView view)
    {
        if (!painting || route == null) return;

        Handles.BeginGUI();
        GUI.Label(new Rect(10, 10, 600, 20), $"Route Painter ON: adding to {route.name}, floor Y = {floorY:F2}");
        Handles.EndGUI();

        Event e = Event.current;
        int id = GUIUtility.GetControlID(FocusType.Passive);
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);

        if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
        {
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (HitNavMesh(ray, out Vector3 hit)) AddWaypoint(hit);
            else Debug.LogWarning("[RoutePainter] No NavMesh of the chosen floor under the mouse.");
            e.Use();
        }
    }

    private void AddWaypoint(Vector3 pos)
    {
        var go = new GameObject("WP_" + (route.childCount + 1));
        Undo.RegisterCreatedObjectUndo(go, "Add waypoint");
        Undo.SetTransformParent(go.transform, route, "Add waypoint");
        go.transform.position = pos;
    }

    private bool HitNavMesh(Ray ray, out Vector3 hit)
    {
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        float best = float.MaxValue;
        for (int i = 0; i + 2 < tri.indices.Length; i += 3)
        {
            Vector3 a = tri.vertices[tri.indices[i]];
            Vector3 b = tri.vertices[tri.indices[i + 1]];
            Vector3 c = tri.vertices[tri.indices[i + 2]];
            if (Mathf.Abs(a.y - floorY) > tolerance || Mathf.Abs(b.y - floorY) > tolerance
                || Mathf.Abs(c.y - floorY) > tolerance) continue;
            if (RayTri(ray, a, b, c, out float t) && t < best) best = t;
        }
        hit = best < float.MaxValue ? ray.origin + ray.direction * best : Vector3.zero;
        return best < float.MaxValue;
    }

    private static bool RayTri(Ray r, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        t = 0f;
        Vector3 e1 = b - a, e2 = c - a;
        Vector3 p = Vector3.Cross(r.direction, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-6f) return false;
        float inv = 1f / det;
        Vector3 s = r.origin - a;
        float u = Vector3.Dot(s, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(s, e1);
        float v = Vector3.Dot(r.direction, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t > 0f;
    }
}