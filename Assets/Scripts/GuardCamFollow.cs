using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

// Debug-only camera: follows each guard and the operator to check floating / sinking.
// Q / E = previous / next target, V = behind view / side view.
[RequireComponent(typeof(Camera))]
public class GuardCamFollow : MonoBehaviour
{
    [Tooltip("Leave empty: guards (GuardClassFSM) and objects named Operator_* are found automatically.")]
    [SerializeField] private Transform[] targets;
    [SerializeField] private float distance = 3.5f;
    [SerializeField] private float height = 0.8f;
    [SerializeField] private float lookYOffset = -0.3f;
    [SerializeField] private float smooth = 8f;

    private int index;
    private bool sideView;

    private void Start()
    {
        if (targets == null || targets.Length == 0) FindTargets();
        if (targets.Length == 0) Debug.LogWarning("[GuardCam] No targets found.");
    }

    private void FindTargets()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var g in FindObjectsByType<GuardClassFSM>(FindObjectsSortMode.None))
            list.Add(g.transform);
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.StartsWith("Operator_") && t.GetComponent<UnityEngine.AI.NavMeshAgent>() != null)
                list.Add(t);
        list.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        targets = list.ToArray();
    }

    private void Update()
    {
        if (targets == null || targets.Length == 0) return;
        if (Next()) index = (index + 1) % targets.Length;
        if (Prev()) index = (index - 1 + targets.Length) % targets.Length;
        if (Toggle()) sideView = !sideView;
    }

    private void LateUpdate()
    {
        if (targets == null || targets.Length == 0) return;
        Transform t = targets[index];
        if (t == null) return;

        Vector3 dir = sideView ? t.right : -t.forward;
        Vector3 wantPos = t.position + dir * distance + Vector3.up * height;
        transform.position = Vector3.Lerp(transform.position, wantPos, smooth * Time.deltaTime);
        transform.LookAt(t.position + Vector3.up * lookYOffset);
    }

    private void OnGUI()
    {
        if (targets == null || targets.Length == 0) return;
        Transform t = targets[index];
        if (t == null) return;

        string state = "";
        var fsm = t.GetComponent<GuardClassFSM>();
        if (fsm != null) state = "  |  " + fsm.CurrentStateName;

        string gap = FeetGapText(t, out Color col);
        var style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(15, 10, 800, 30), t.name + state + "   (Q / E: change, V: view)", style);
        style.normal.textColor = col;
        GUI.Label(new Rect(15, 40, 800, 30), gap, style);
    }

    // Lowest visible renderer point vs. the floor under the target (approximate).
    private string FeetGapText(Transform t, out Color col)
    {
        col = Color.white;
        float lowest = float.MaxValue;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.gameObject == t.gameObject) continue;
            lowest = Mathf.Min(lowest, r.bounds.min.y);
        }
        if (lowest == float.MaxValue) return "feet: no renderer found";

        float floorY = float.NaN, best = float.MaxValue;
        foreach (var h in Physics.RaycastAll(t.position + Vector3.up * 0.5f, Vector3.down, 10f))
        {
            if (h.collider.isTrigger || h.collider.transform.IsChildOf(t)) continue;
            if (h.distance < best) { best = h.distance; floorY = h.point.y; }
        }
        if (float.IsNaN(floorY)) return "feet: no floor collider under him";

        float gap = lowest - floorY;
        col = Mathf.Abs(gap) < 0.1f ? Color.green : Color.red;
        string verdict = gap > 0.1f ? "FLOATING" : gap < -0.1f ? "SINKING" : "OK";
        return "feet vs floor: " + gap.ToString("+0.00;-0.00") + " m  " + verdict;
    }

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    private bool Next()   => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
    private bool Prev()   => Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
    private bool Toggle() => Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
    private bool Next()   => Input.GetKeyDown(KeyCode.E);
    private bool Prev()   => Input.GetKeyDown(KeyCode.Q);
    private bool Toggle() => Input.GetKeyDown(KeyCode.V);
#endif
}