using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Reports which doors in the selected hierarchy support guard interaction.
/// </summary>
public static class DoorReport
{
    [MenuItem("Tools/Guard AI/Report Integrated Doors In Selected Group")]
    private static void Run()
    {
        GameObject group = Selection.activeGameObject;
        if (group == null)
        {
            Debug.LogWarning("[DoorReport] Select the Doors object first.");
            return;
        }

        StringBuilder report = new StringBuilder();
        report.AppendLine("[DoorReport] name | supported door | GuardDoor | world position");

        int supported = 0;
        int withGuardControl = 0;

        foreach (MonoBehaviour component in group.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(component is IGuardOperableDoor door))
                continue;

            supported++;
            bool hasGuardDoor = component.GetComponent<GuardDoor>() != null;
            if (hasGuardDoor)
                withGuardControl++;

            Vector3 p = door.GuardDoorWorldPosition;
            report.AppendLine(
                component.name + " | " + component.GetType().Name + " | " +
                hasGuardDoor + " | " + p.ToString("F2"));
        }

        Debug.Log(report.ToString() +
                  "[DoorReport] supported doors: " + supported +
                  ", with GuardDoor: " + withGuardControl);
    }
}
