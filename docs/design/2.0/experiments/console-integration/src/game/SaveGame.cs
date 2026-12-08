// "User" code under Assets/Game. Each case is one line: the library call and Here() share that line, so the
// returned Site is the call site the developer would want a double-click to reach.
// The error value is created in Load() (CreateSite) and logged elsewhere.
using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using Object = UnityEngine.Object;
using A = ProbeLib.Assets;
using E = ProbeLib.Embedded;
using F = ProbeLib.File;
using C = ProbeLib.Cache;
using M = ProbeLib.Mapped;
using Recipe;

namespace Game
{
    public struct Site
    {
        public string File; public int Line; public string Member;
        public override string ToString() => File + ":" + Line + " (" + Member + ")";
    }

    public static class SaveGame
    {
        public static Site Here([CallerFilePath] string f = "", [CallerLineNumber] int l = 0, [CallerMemberName] string m = "")
            => new Site { File = f, Line = l, Member = m };

        // The creation site of the scenario (line of ProbeError.New is CreateSite.Line).
        public static F.ProbeError Load() { return F.ProbeError.New("Save.Corrupt"); }
        public static Site CreateSite => new Site { File = Load().File, Line = Load().Line, Member = Load().Member };

        // a: baseline, four homes of the same library code
        public static Site A_Assets(string m, Object c)   { A.Log.Plain(m, c); return Here(); }
        public static Site A_Embedded(string m, Object c) { E.Log.Plain(m, c); return Here(); }
        public static Site A_File(string m, Object c)     { F.Log.Plain(m, c); return Here(); }
        public static Site A_Cache(string m, Object c)    { C.Log.Plain(m, c); return Here(); }
        public static Site A_Mapped(string m, Object c)   { M.Log.Plain(m, c); return Here(); }

        // b: [HideInCallstack]
        public static Site B_Assets(string m, Object c)   { A.Log.Hidden(m, c); return Here(); }
        public static Site B_Embedded(string m, Object c) { E.Log.Hidden(m, c); return Here(); }
        public static Site B_File(string m, Object c)     { F.Log.Hidden(m, c); return Here(); }
        public static Site B_Cache(string m, Object c)    { C.Log.Hidden(m, c); return Here(); }
        public static Site B_Nested(string m, Object c)   { F.Log.HiddenNested(m, c); return Here(); }
        public static Site B_OuterOnly(string m, Object c) { F.Log.HiddenOuterOnly(m, c); return Here(); }

        // c: other attributes
        public static Site C_StackTraceHidden(string m, Object c)    { F.Log.StackTraceHiddenAttr(m, c); return Here(); }
        public static Site C_DebuggerHidden(string m, Object c)      { F.Log.DebuggerHiddenAttr(m, c); return Here(); }
        public static Site C_DebuggerStepThrough(string m, Object c) { F.Log.DebuggerStepThroughAttr(m, c); return Here(); }
        public static Site C_Inlined(string m, Object c)             { F.Log.Inlined(m, c); return Here(); }
        public static Site C_InlinedAssets(string m, Object c)       { A.Log.Inlined(m, c); return Here(); }

        // d: NoStacktrace + synthetic frame in the message (message built by the caller of the case)
        public static Site D_NoStacktrace(string m, Object c)  { F.Log.NoStacktrace(m, c); return Here(); }
        public static Site D_WithStacktrace(string m, Object c) { F.Log.WithStacktraceHidden(m, c); return Here(); }

        // f: LogException with a synthetic StackTrace
        public static Site F_Exception(string m, string trace, Object c)       { F.Log.Exception(new F.SyntheticTraceException(m, trace), c); return Here(); }
        public static Site F_ExceptionHidden(string m, string trace, Object c) { F.Log.ExceptionHidden(new F.SyntheticTraceException(m, trace), c); return Here(); }

        // scenario: created in Load(), logged here
        public static Site S_LogIfFailed(Object c) { var e = Load(); F.Log.LogIfFailed(e, c); return Here(); }

        // h: redirect through [OnOpenAsset]; and a different entry logged from the same line
        public static Site H_Redirectable(Object c) { var e = Load(); F.Log.LogIfFailedRedirectable(e, c); return Here(); }
        public static Site H_SameLineOther(string m, Object c) { var e = Load(); F.Log.LogIfFailedRedirectable(e, c); Debug.LogError(m, c); return Here(); }

        // r: the recommended recipe (src/recipe/ConsoleFriendlyErrors.cs)
        public static Result LoadR() { return Result.Fail(Recipe.Error.New("Save.Corrupt")); }
        public static Site R_Recipe(Object c) { var r = LoadR(); r.LogIfFailed(c); return Here(); }

        // x: diagnostics
        public static Site X_UserLogFormat(string m, Object c) { Debug.LogFormat(LogType.Error, LogOption.None, c, "{0}", m); return Here(); }
        public static Site X_LibFormatPlain(string m, Object c) { F.Log.FormatPlain(m, c); return Here(); }
        public static Site X_LibErrorFormatHidden(string m, Object c) { F.Log.ErrorFormatHidden(m, c); return Here(); }
        public static Site X_LibLoggerHidden(string m, Object c) { F.Log.LoggerHidden(m, c); return Here(); }

        // i: plain Debug.LogError from user code, through whatever ILogHandler is installed
        public static Site I_UserLogError(string m, Object c) { Debug.LogError(m, c); return Here(); }
    }
}
