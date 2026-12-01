using System;

// Mailbox for noises. Emitters call Emit(); HearingSensors listen to NoiseEmitted.
public static class NoiseSystem
{
    public static event Action<NoiseEvent> NoiseEmitted;

    public static void Emit(NoiseEvent noise)
    {
        NoiseEmitted?.Invoke(noise);
    }
}