using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class DebugUpperNavMeshMap
{
    [MenuItem("Gardien Furtif/Debug Upper NavMesh Map")]
    public static void Run()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[NavMap] upper floor (y=3.45). # = NavMesh, . = none. x from -17 to -3 (left to right), z from -1 (top) to -12 (bottom), step 0.5 m");

        for (float z = -1f; z >= -12f; z -= 0.5f)
        {
            for (float x = -17f; x <= -3f; x += 0.5f)
            {
                bool found = NavMesh.SamplePosition(new Vector3(x, 3.45f, z), out NavMeshHit hit, 0.3f, NavMesh.AllAreas);
                sb.Append(found && Mathf.Abs(hit.position.y - 3.45f) < 0.5f ? '#' : '.');
            }
            sb.AppendLine("   z=" + z.ToString("F1"));
        }

        Debug.Log(sb.ToString());
    }
}