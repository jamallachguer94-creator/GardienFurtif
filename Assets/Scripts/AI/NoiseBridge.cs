using UnityEngine;

// Forwards Jamal's NoiseEmitter events to my NoiseSystem so guards can hear the real player.
public static class NoiseBridge
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        NoiseEmitter.OnNoiseEmitted -= Forward;
        NoiseEmitter.OnNoiseEmitted += Forward;
    }

    private static void Forward(Vector3 position, float radius)
    {
        NoiseSystem.Emit(new NoiseEvent(position, radius));
    }
}