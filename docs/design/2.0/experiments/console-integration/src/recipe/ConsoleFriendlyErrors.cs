// Recommended recipe (public API only, Unity 6000.0 and 7000.0):
//  1. The error value records its creation site with [CallerFilePath]/[CallerLineNumber]/[CallerMemberName]
//     (constants written into the caller's code: no run-time cost beyond storing them).
//  2. Every library method between the user's call and Debug.LogError carries [HideInCallstack]. The Console then
//     resolves the entry's file/line (double-click target) to the first frame outside the library: the call site of
//     LogIfFailed. Debug.LogError / Debug.LogException only: on Unity 6000.0 a hidden method that calls
//     Debug.LogFormat(LogType, LogOption, ...) resolves to the wrong frame (see README).
//  3. The context object goes to Debug.LogError(message, context): single-click pings it.
//  4. The creation site is written into the message as a rich-text link <a href="Assets/..." line="N">: one click on
//     it in the Console's detail pane opens the creation site (EditorGUI.hyperLinkClicked ->
//     LogEntries.OpenFileOnSpecificLineAndColumn). Editor only; players print "file:line" instead.
// Not achieved with public API: making the *double-click* open the creation site (needs an [OnOpenAsset] hack or
// internal API, see README).
using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Recipe
{
    public readonly struct Error
    {
        public readonly string Code;
        public readonly string File;    // absolute path of the build machine unless the project maps it (-pathmap)
        public readonly int Line;
        public readonly string Member;

        private Error(string code, string file, int line, string member) { Code = code; File = file; Line = line; Member = member; }

        public static Error New(string code,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0, [CallerMemberName] string member = "")
            => new Error(code, file, line, member);
    }

    public readonly struct Result
    {
        public readonly bool IsFailure;
        public readonly Error Error;
        private Result(bool failure, Error error) { IsFailure = failure; Error = error; }
        public static Result Ok() => default;
        public static Result Fail(Error error) => new Result(true, error);
    }

    public static class ResultLogging
    {
        [HideInCallstack]
        public static void LogIfFailed(this Result result, Object context = null)
        {
            if (result.IsFailure) Emit(result.Error, context);
        }

        // Hidden as well: one visible library frame would become the double-click target.
        [HideInCallstack]
        private static void Emit(in Error error, Object context)
        {
            Debug.LogError(Describe(error), context);
        }

        public static string Describe(in Error error)
        {
#if UNITY_EDITOR
            string path = ProjectRelative(error.File);
            return error.Code + "\n(created in " + error.Member + " at <a href=\"" + path + "\" line=\"" + error.Line + "\">"
                   + path + ":" + error.Line + "</a>)";
#else
            return error.Code + " (created in " + error.Member + " at " + System.IO.Path.GetFileName(error.File) + ":" + error.Line + ")";
#endif
        }

#if UNITY_EDITOR
        private static string s_ProjectRoot;

        // "Assets/..." for project files; anything else (a file: package outside the project, the package cache) keeps
        // its absolute path, which the link handler hands to the code editor directly.
        // The Editor's working directory is the project folder; unlike Application.dataPath it can be read from any thread.
        private static string ProjectRelative(string file)
        {
            if (string.IsNullOrEmpty(file)) return file;
            if (s_ProjectRoot == null)
                s_ProjectRoot = System.IO.Directory.GetCurrentDirectory().Replace('\\', '/').TrimEnd('/') + "/";
            file = file.Replace('\\', '/');
            return file.StartsWith(s_ProjectRoot, StringComparison.Ordinal) ? file.Substring(s_ProjectRoot.Length) : file;
        }
#endif
    }
}
