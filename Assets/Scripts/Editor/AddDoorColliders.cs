using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddDoorColliders
{
    [MenuItem("Tools/Guard AI/Add Colliders To Selected Doors Group")]
    private static void Run()
    {
        GameObject group = Selection.activeGameObject;
        if (group == null)
        {
            Debug.LogWarning("[DoorColliders] Select the Doors object in the Hierarchy first.");
            return;
        }

        int added = 0, skipped = 0, noMesh = 0;

        foreach (Transform door in group.transform)
        {
            bool hasSolid = false;
            foreach (Collider c in door.GetComponents<Collider>())
                if (!c.isTrigger) hasSolid = true;
            if (hasSolid) { skipped++; continue; }

            Renderer[] renderers = door.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { noMesh++; continue; }

            Bounds local = new Bounds();
            bool first = true;
            foreach (Renderer r in renderers)
            {
                Bounds lb = r.localBounds;
                Matrix4x4 m = door.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3(
                        (i & 1) == 0 ? -1f : 1f,
                        (i & 2) == 0 ? -1f : 1f,
                        (i & 4) == 0 ? -1f : 1f));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (first) { local = new Bounds(p, Vector3.zero); first = false; }
                    else local.Encapsulate(p);
                }
            }

            BoxCollider box = Undo.AddComponent<BoxCollider>(door.gameObject);
            box.isTrigger = false;
            box.center = local.center;
            box.size = Vector3.Max(local.size, Vector3.one * 0.1f);
            added++;
        }

        EditorSceneManager.MarkSceneDirty(group.scene);
        Debug.Log($"[DoorColliders] added {added}, already had one {skipped}, no mesh {noMesh}.");
    }
}