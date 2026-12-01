#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Exports a text-only inventory of locally installed third-party prefabs.
/// It does not copy or redistribute any model, texture, material, or other asset files.
/// </summary>
public static class LocalPrefabInventoryExporter
{
    private static readonly string[] SearchFolders =
    {
        "Assets/FreeOpenBuilding_1.1.2/FOB_1/Prefab",
        "Assets/FreeOpenBuilding_1.1.2/FOB_Props",
        "Assets/nappin/OfficeEssentialsPack/Prefabs"
    };

    [MenuItem("Tools/Gardien Furtif/Export Local Prefab Inventory")]
    public static void ExportInventory()
    {
        var lines = new List<string>
        {
            "Gardien Furtif - Local Prefab Inventory",
            "Text-only list generated from locally installed packages.",
            "No third-party model, material, texture, or prefab source files are copied.",
            ""
        };

        int total = 0;

        foreach (string folder in SearchFolders)
        {
            lines.Add("[" + folder + "]");

            if (!AssetDatabase.IsValidFolder(folder))
            {
                lines.Add("Folder not found locally.");
                lines.Add("");
                continue;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            var entries = guids
                .Select(guid => new { Guid = guid, Path = AssetDatabase.GUIDToAssetPath(guid) })
                .Where(entry => !string.IsNullOrEmpty(entry.Path))
                .GroupBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (entries.Length == 0)
                lines.Add("No prefab assets found.");
            else
            {
                foreach (var entry in entries)
                {
                    lines.Add(Path.GetFileNameWithoutExtension(entry.Path) +
                        " | GUID: " + entry.Guid +
                        " | " + entry.Path);
                    total++;
                }
            }

            lines.Add("");
        }

        const string outputFolder = "Assets/ProjectDocumentation";
        const string outputPath = outputFolder + "/LocalPrefabInventory.txt";

        Directory.CreateDirectory(outputFolder);
        File.WriteAllText(outputPath, string.Join(Environment.NewLine, lines), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Prefab Inventory Exported",
            "Found " + total + " prefab(s).\n\nCreated:\n" + outputPath +
            "\n\nThis is a text-only inventory; your original asset packages remain local.",
            "OK");
        EditorUtility.RevealInFinder(outputPath);
    }
}
#endif
