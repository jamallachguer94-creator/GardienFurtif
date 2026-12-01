using System.Text;
using UnityEditor;
using UnityEngine;

public static class DoorReport
{
    [MenuItem("Tools/Guard AI/Report Doors In Selected Group")]
    private static void Run()
    {
        GameObject group = Selection.activeGameObject;
        if (group == null)
        {
            Debug.LogWarning("[DoorReport] Select the Doors object first.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[DoorReport] name | DoorMech | GuardDoor | width | thick | pivot-to-centre | flags");

        foreach (Transform door in group.transform)
        {
            string flags = "";
            float width = 0f, thick = 0f, pivot = 0f;

            Renderer[] rs = door.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
            {
                flags += "NO-MESH ";
            }
            else
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                width = Mathf.Max(b.size.x, b.size.z);
                thick = Mathf.Min(b.size.x, b.size.z);
                Vector3 d = b.center - door.position;
                d.y = 0f;
                pivot = d.magnitude;
                if (pivot < width * 0.25f) flags += "PIVOT-IN-CENTRE ";
                if (thick > width * 0.35f) flags += "ANGLED-OR-OPEN ";
            }

            bool dm = door.GetComponent<DoorMech>() != null;
            bool gd = door.GetComponent<GuardDoor>() != null;
            if (!dm) flags += "NO-DOORMECH ";
            if (!gd) flags += "NO-GUARDDOOR ";

            sb.AppendLine($"{door.name} | {dm} | {gd} | {width:F2} | {thick:F2} | {pivot:F2} | {flags}");
        }

        Debug.Log(sb.ToString());
    }
}