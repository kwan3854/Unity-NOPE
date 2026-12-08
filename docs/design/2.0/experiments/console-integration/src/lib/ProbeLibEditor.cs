// Mechanism h: an [OnOpenAsset] handler in the library's Editor assembly (only in the "File" copy, asmdef
// ProbeLib.File.Editor). When an open request arrives for a (file, line) at which LogIfFailedRedirectable logged an
// error, it opens the error's creation site instead and swallows the original request.
// It cannot see where a request comes from: it receives an asset id, a line and a column, nothing else.
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditorInternal;
using UnityEngine;

namespace ProbeLib.File.Editor
{
    public static class ConsoleRedirect
    {
        /// <summary>Off by default so that it does not disturb the other measurements.</summary>
        public static bool Enabled;
        public static string LastDecision = "";
        private static bool s_Inside;

#if UNITY_7000_0_OR_NEWER
        [OnOpenAsset(-2000)]
        private static bool OnOpen(EntityId id, int line, int column) => Handle(EditorUtility.EntityIdToObject(id), line, column);
#else
        [OnOpenAsset(-2000)]
        private static bool OnOpen(int instanceId, int line, int column) => Handle(EditorUtility.InstanceIDToObject(instanceId), line, column);
#endif

        private static bool Handle(Object asset, int line, int column)
        {
            if (!Enabled || s_Inside || asset == null) return false;
            string assetPath = AssetDatabase.GetAssetPath(asset);
            string absolute = ToAbsolute(assetPath);
            if (absolute == null || !OpenRedirects.TryGet(absolute, line, out string targetFile, out int targetLine))
            {
                LastDecision = "pass " + assetPath + ":" + line;
                return false;
            }

            LastDecision = "redirect " + assetPath + ":" + line + " -> " + targetFile + ":" + targetLine;
            s_Inside = true;
            try
            {
                string targetAsset = ToAssetPath(targetFile);
                var script = targetAsset == null ? null : AssetDatabase.LoadAssetAtPath<MonoScript>(targetAsset);
                if (script != null) AssetDatabase.OpenAsset(script, targetLine);
                else InternalEditorUtility.OpenFileAtLineExternal(targetFile, targetLine);
            }
            finally { s_Inside = false; }
            return true;
        }

        private static string ToAbsolute(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            if (assetPath.StartsWith("Packages/"))
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
                if (info == null) return null;
                string rest = assetPath.Substring(info.assetPath.Length).TrimStart('/');
                return Path.Combine(info.resolvedPath, rest).Replace('\\', '/');
            }
            return Path.GetFullPath(assetPath).Replace('\\', '/');
        }

        private static string ToAssetPath(string absolute)
        {
            string root = Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
            absolute = absolute.Replace('\\', '/');
            return absolute.StartsWith(root) ? absolute.Substring(root.Length) : null;
        }
    }
}
