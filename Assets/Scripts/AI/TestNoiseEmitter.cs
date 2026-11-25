using UnityEngine;

// TEMPORARY: stands in for Jamal's NoiseEmitter. Press N in Play mode (Game view focused),
// or use the component's ⋮ menu > "Emit noise now".
public class TestNoiseEmitter : MonoBehaviour
{
    [SerializeField] private float radius = 8f;

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.N)) EmitNow();
#endif
    }

    [ContextMenu("Emit noise now")]
    private void EmitNow()
    {
        Debug.Log($"[TestNoiseEmitter] noise at {transform.position} radius {radius}");
        NoiseSystem.Emit(new NoiseEvent(transform.position, radius));
    }
}