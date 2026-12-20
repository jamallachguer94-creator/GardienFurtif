#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Reopens the primary gameplay scene additively and captures missing-prefab GUIDs
/// reported by the Unity Editor. The scene is never saved or modified.
/// </summary>
public static class MissingPrefabGuidScanner
{
    private const string ScenePath = "Assets/Scenes/Office_Heist_AI_Test.unity";
    private const string InventoryPath = "Assets/ProjectDocumentation/LocalPrefabInventory.txt";
    private const string ReportPath = "Assets/ProjectDocumentation/MissingPrefabReport.txt";

    private static readonly Regex MissingGuidRegex = new Regex(
        @"Missing Prefab with guid:\\s*([0-9a-f]{32})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private sealed class InventoryEntry
    {
        public string Name;
        public string Path;
    }

    private static Dictionary<string, int> capturedCounts;
    private static List<string> capturedMessages;

    [MenuItem("Tools/Gardien Furtif/Scan Missing Prefab GUIDs")]
    public static void Scan()
    {
        Scene existing = SceneManager.GetSceneByPath(ScenePath);
        if (existing.IsValid() && existing.isLoaded)
        {
            EditorUtility.DisplayDialog(
                "Missing Prefab GUID Scanner",
                "Close Office_Heist_AI_Test.unity first, then run this scan again. The scanner must reload the scene to capture Unity's missing-prefab messages.",
                "OK");
            return;
        }

        if (!File.Exists(ScenePath))
        {
            EditorUtility.DisplayDialog("Missing Prefab GUID Scanner",
                "Scene not found: " + ScenePath, "OK");
            return;
        }

        capturedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        capturedMessages = new List<string>();

        Scene openedScene = default(Scene);
        bool opened = false;
        string scanError = null;

        EditorApplication.logMessageReceived += CaptureLog;
        try
        {
            openedScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            opened = openedScene.IsValid() && openedScene.isLoaded;
            if (!opened)
                scanError = "Unity did not load the gameplay scene.";
        }
        catch (Exception exception)
        {
            scanError = exception.GetType().Name + ": " + exception.Message;
        }
        finally
        {
            EditorApplication.logMessageReceived -= CaptureLog;

            if (opened && openedScene.IsValid() && openedScene.isLoaded)
                EditorSceneManager.CloseScene(openedScene, true);
        }

        Dictionary<string, InventoryEntry> inventory = ReadInventory();
        StringBuilder report = new StringBuilder();
        report.AppendLine("GARDIEN FURTIF — MISSING PREFAB GUID REPORT");
        report.AppendLine("Scene: " + ScenePath);
        report.AppendLine("Scan date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine("The scanner opened and closed the scene additively; it did not save scene changes.");
        report.AppendLine();

        if (!string.IsNullOrEmpty(scanError))
            report.AppendLine("SCAN ERROR: " + scanError);

        report.AppendLine("Unique missing prefab GUIDs captured: " + capturedCounts.Count);
        report.AppendLine();

        if (capturedCounts.Count == 0)
        {
            report.AppendLine("No 'Missing Prefab with guid' messages were captured during this scene load.");
            report.AppendLine("Check the Unity Console manually if it still displays missing-prefab warnings.");
        }
        else
        {
            foreach (KeyValuePair<string, int> item in capturedCounts)
            {
                string guid = item.Key;
                report.AppendLine("GUID: " + guid + " (occurrences: " + item.Value + ")");

                InventoryEntry entry;
                if (inventory.TryGetValue(guid, out entry))
                {
                    report.AppendLine("  Prefab: " + entry.Name);
                    report.AppendLine("  Expected package path: " + entry.Path);
                    report.AppendLine("  Pack: " + GetPackName(entry.Path));
                }
                else
                {
                    string resolvedPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!string.IsNullOrEmpty(resolvedPath))
                        report.AppendLine("  AssetDatabase path: " + resolvedPath);
                    else
                        report.AppendLine("  No matching entry in LocalPrefabInventory.txt.");
                }

                report.AppendLine();
            }
        }

        if (capturedMessages.Count > 0)
        {
            report.AppendLine("RAW CONSOLE MESSAGES");
            foreach (string message in capturedMessages)
                report.AppendLine("- " + message);
        }

        string folder = Path.GetDirectoryName(ReportPath);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        File.WriteAllText(ReportPath, report.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        Debug.Log(report.ToString());
        EditorUtility.DisplayDialog(
            "Missing Prefab GUID Scanner",
            "Scan complete. Captured " + capturedCounts.Count + " unique missing prefab GUID(s).\n\nReport saved to:\n" + ReportPath,
            "OK");

        capturedCounts = null;
        capturedMessages = null;
    }

    private static void CaptureLog(string condition, string stackTrace, LogType type)
    {
        if (capturedCounts == null || capturedMessages == null ||
            condition.IndexOf("Missing Prefab", StringComparison.OrdinalIgnoreCase) < 0)
            return;

        capturedMessages.Add(condition);

        MatchCollection matches = MissingGuidRegex.Matches(condition);
        foreach (Match match in matches)
        {
            string guid = match.Groups[1].Value;
            int count;
            capturedCounts.TryGetValue(guid, out count);
            capturedCounts[guid] = count + 1;
        }
    }

    private static Dictionary<string, InventoryEntry> ReadInventory()
    {
        Dictionary<string, InventoryEntry> entries =
            new Dictionary<string, InventoryEntry>(StringComparer.OrdinalIgnoreCase);

        if (!File.Exists(InventoryPath))
            return entries;

        Regex lineRegex = new Regex(
            @"^(.+?)\\s+\\|\\s+GUID:\\s*([0-9a-f]{32})\\s+\\|\\s*(Assets/.+)$",
            RegexOptions.IgnoreCase);

        foreach (string line in File.ReadAllLines(InventoryPath))
        {
            Match match = lineRegex.Match(line);
            if (!match.Success)
                continue;

            string guid = match.Groups[2].Value;
            if (!entries.ContainsKey(guid))
            {
                entries.Add(guid, new InventoryEntry
                {
                    Name = match.Groups[1].Value.Trim(),
                    Path = match.Groups[3].Value.Trim()
                });
            }
        }

        return entries;
    }

    private static string GetPackName(string path)
    {
        if (path.IndexOf("OfficeEssentialsPack", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Office Pack - Free (nappin)";
        if (path.IndexOf("FreeOpenBuilding", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Free Open Building (D Dr.Bean)";
        return "Unclassified package";
    }
}
#endif
