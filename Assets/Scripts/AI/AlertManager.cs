using System;
using UnityEngine;

// Radio between guards: anyone calls Report(), every guard listens to AlertRaised.
public static class AlertManager
{
    public static event Action<Vector3, GameObject> AlertRaised;

    public static void Report(Vector3 lastKnownPosition, GameObject source)
    {
        string who = source != null ? source.name : "unknown";
        Debug.Log($"[AlertManager] alert from {who} at {lastKnownPosition}");
        AlertRaised?.Invoke(lastKnownPosition, source);
    }
}