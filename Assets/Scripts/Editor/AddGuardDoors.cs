using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Select a Doors parent/group and run this command. A GuardDoor controller
/// is added beside each existing project door component.
/// </summary>
public static class AddGuardDoors
{
    [MenuItem("Tools/Guard AI/Add Guard Door Controllers To Selected Group")]
    private static void Run()
    {
        int added = 0;
        int alreadyPresent = 0;

        foreach (GameObject group in Selection.gameObjects)
        {
            if (group == null)
                continue;

            MonoBehaviour[] components = group.GetComponentsInChildren<MonoBehaviour>(true);
            HashSet<GameObject> processed = new HashSet<GameObject>();

            foreach (MonoBehaviour component in components)
            {
                if (!(component is IGuardOperableDoor))
                    continue;

                GameObject target = component.gameObject;
                if (!processed.Add(target))
                    continue;

                if (target.GetComponent<GuardDoor>() != null)
                {
                    alreadyPresent++;
                    continue;
                }

                Undo.AddComponent<GuardDoor>(target);
                added++;
            }

            EditorSceneManager.MarkSceneDirty(group.scene);
        }

        Debug.Log("[AddGuardDoors] Added " + added + " controllers; already configured: " + alreadyPresent + ".");
    }
}
