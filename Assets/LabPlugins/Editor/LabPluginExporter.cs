using System;
using System.IO;
using UnityEditor;
using UnityEngine;

internal static class LabPluginExporter
{
    // The Python dependency scan supplies exact paths so demos and legacy assets stay out.
    public static void Export()
    {
        string release = Path.GetFullPath("Deliverables/LabPlugins-1.3");
        Directory.CreateDirectory(release);
        foreach (string module in new[] { "UI", "AI" })
        {
            string list = Path.Combine("Tools/LabPlugins", module + "-assets.txt");
            string[] paths = File.ReadAllLines(list);
            if (paths.Length == 0 || Array.Exists(paths, path => string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path))))
                throw new InvalidOperationException("Invalid Lab" + module + " export list.");
            string output = Path.Combine(release, "Lab" + module + "-1.3.unitypackage");
            AssetDatabase.ExportPackage(paths, output, ExportPackageOptions.Default);
            Debug.Log("LAB_EXPORTED " + output);
        }
    }
}
