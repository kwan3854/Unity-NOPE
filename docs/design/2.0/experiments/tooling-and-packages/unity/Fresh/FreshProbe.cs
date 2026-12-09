// Copied into a project made with -createProject, after creation, to read the Enter Play Mode settings through the API.
//   -executeMethod FreshProbe.Report -probeOut <file>
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class FreshProbe
{
    public static void Report()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-probeOut");
        string text = "unity=" + Application.unityVersion +
                      "\tenterPlayModeOptionsEnabled=" + EditorSettings.enterPlayModeOptionsEnabled +
                      "\tenterPlayModeOptions=" + EditorSettings.enterPlayModeOptions + " (" + (int)EditorSettings.enterPlayModeOptions + ")" +
                      "\tenum=" + string.Join(",", Enum.GetNames(typeof(EnterPlayModeOptions)).Select(n => n + "=" + (int)Enum.Parse(typeof(EnterPlayModeOptions), n))) + "\n";
        if (i >= 0 && i + 1 < args.Length) File.WriteAllText(args[i + 1], text);
        Debug.Log("FRESH_PROBE " + text);
    }
}
