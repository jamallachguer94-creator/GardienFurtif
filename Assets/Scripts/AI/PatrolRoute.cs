using UnityEngine;
using UnityEngine.AI;

// Put this on a parent object whose children are the waypoints, in order.
// Scene view: green sphere = on the NavMesh, red = NOT on the NavMesh (move it).
public class PatrolRoute : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        int n = transform.childCount;
        for (int i = 0; i < n; i++)
        {
            Transform p = transform.GetChild(i);
            bool onNavMesh = NavMesh.SamplePosition(p.position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas);
            Gizmos.color = onNavMesh ? Color.green : Color.red;
            Gizmos.DrawSphere(p.position, 0.3f);

            Gizmos.color = Color.yellow;
            Transform next = transform.GetChild((i + 1) % n);
            Gizmos.DrawLine(p.position, next.position);
        }
    }
}