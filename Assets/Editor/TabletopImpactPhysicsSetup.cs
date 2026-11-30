#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds the tabletop sprint-impact behaviour to the active Ch32 player
/// without changing any existing movement, animator, door or environment settings.
/// </summary>
public static class TabletopImpactPhysicsSetup
{
    [MenuItem("Tools/Gardien Furtif/Player/08 - Enable Tabletop Knockback + Sound", priority = 18)]
    public static void AddTabletopImpactPhysics()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(
                "Tabletop Knockback",
                "Stop Play Mode first, then run this setup again.",
                "OK");
            return;
        }

        GameObject player = GameObject.Find("Ch32_Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog(
                "Tabletop Knockback",
                "Could not find Ch32_Player in the active scene. No objects were changed.",
                "OK");
            return;
        }

        TabletopImpactPhysics existing = player.GetComponent<TabletopImpactPhysics>();
        if (existing != null)
        {
            EditorUtility.DisplayDialog(
                "Tabletop Knockback",
                "Tabletop knockback is already enabled on Ch32_Player.",
                "OK");
            return;
        }

        Undo.AddComponent<TabletopImpactPhysics>(player);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.SetDirty(player);

        EditorUtility.DisplayDialog(
            "Tabletop Knockback Enabled",
            "Added to Ch32_Player:\n\n" +
            "• Sprint into a table/desk to knock loose objects off it\n" +
            "• Objects receive Rigidbody physics and fall to the floor\n" +
            "• A local clatter sound plays at the impact\n" +
            "• Guards can hear the impact noise\n\n" +
            "The table itself, player movement, Animator, doors and environment remain unchanged.\n\n" +
            "Save the scene with Ctrl+S, then test with Left Shift + W into a table.",
            "OK");
    }
}
#endif
