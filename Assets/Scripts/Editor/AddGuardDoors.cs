using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Select the "Doors" group, run the menu item: every door gets a GuardDoor controller.
public static class AddGuardDoors
{
    [MenuItem("Tools/Guard AI/Add Guard Doors To Selected Doors Group")]
    private static void Run()
    {
        int controllers = 0, pairs = 0, mechAdded = 0, skipped = 0;

        foreach (GameObject group in Selection.gameObjects)
        {
            var doors = new List<Transform>();
            foreach (Transform child in group.transform) doors.Add(child);

            foreach (Transform d in doors)
            {
                if (d.GetComponent<DoorMech>() == null)
                {
                    Undo.AddComponent<DoorMech>(d.gameObject);
                    mechAdded++;
                }
                foreach (Transform t in d.GetComponentsInChildren<Transform>(true))
                {
                    StaticEditorFlags f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                }
            }

            var used = new HashSet<Transform>();
            foreach (Transform d in doors)
            {
                if (used.Contains(d)) continue;
                used.Add(d);
                if (d.GetComponent<GuardDoor>() != null) { skipped++; continue; }

                Transform partner = null;
                if (d.name.StartsWith("DoorEntry_"))
                {
                    foreach (Transform o in doors)
                    {
                        if (o == d || used.Contains(o) || !o.name.StartsWith("DoorEntry_")) continue;
                        Vector3 delta = o.position - d.position;
                        if (Mathf.Abs(delta.y) < 1f && new Vector2(delta.x, delta.z).magnitude < 3f)
                        {
                            partner = o;
                            break;
                        }
                    }
                }

                GuardDoor gd = Undo.AddComponent<GuardDoor>(d.gameObject);
                var so = new SerializedObject(gd);
                SerializedProperty leaves = so.FindProperty("leaves");
                leaves.arraySize = partner != null ? 2 : 1;
                leaves.GetArrayElementAtIndex(0).objectReferenceValue = d.GetComponent<DoorMech>();
                if (partner != null)
                {
                    leaves.GetArrayElementAtIndex(1).objectReferenceValue = partner.GetComponent<DoorMech>();
                    used.Add(partner);
                    pairs++;
                }
                so.ApplyModifiedProperties();
                controllers++;
            }
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"[AddGuardDoors] controllers added: {controllers} (double doors: {pairs}), DoorMech added: {mechAdded}, already done: {skipped}");
    }
}