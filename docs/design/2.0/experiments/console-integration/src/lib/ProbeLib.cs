// The "library" under test. setup.sh copies this file to four places and replaces LIBID with the copy's name:
//   Assets   -> Assets/ProbeLibAssets/                          (project code under Assets/)
//   Embedded -> Packages/com.probe.lib.embedded/Runtime/          (embedded package, lives in the project)
//   File     -> work*/pkgsrc/com.probe.lib.file/Runtime/          (manifest "file:<folder>", outside the project)
//   Cache    -> work*/pkgsrc/com.probe.lib.cache-1.0.0.tgz        (manifest "file:<tarball>", extracted to Library/PackageCache)
// Every copy has the same line numbers, so a frame "(at <file>:<line>)" tells which copy and which method logged.
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace ProbeLib.LIBID
{
    /// <summary>An error value that remembers where it was created (mechanism g: caller attributes, zero run-time cost).</summary>
    public sealed class ProbeError
    {
        public readonly string Code;
        public readonly string File;    // what [CallerFilePath] gave, or the file of a captured frame
        public readonly int Line;
        public readonly string Member;
        public readonly string Trace;   // only for the trace-capturing variants

        private ProbeError(string code, string file, int line, string member, string trace)
        {
            Code = code; File = file; Line = line; Member = member; Trace = trace;
        }

        // g1: caller attributes. The compiler writes the three values into the call site as constants.
        public static ProbeError New(string code,
            [CallerFilePath] string file = "", [CallerLineNumber] int line = 0, [CallerMemberName] string member = "")
            => new ProbeError(code, file, line, member, null);

        // g2: System.Diagnostics.StackTrace with file info, frame 1 = the caller of NewStackTrace.
        public static ProbeError NewStackTrace(string code)
        {
            var st = new StackTrace(1, true);
            var f = st.FrameCount > 0 ? st.GetFrame(0) : null;
            return new ProbeError(code, f?.GetFileName(), f?.GetFileLineNumber() ?? 0, f?.GetMethod()?.Name, null);
        }

        // g3: like g2 but also renders the whole trace to a string (what a library that keeps the trace pays).
        public static ProbeError NewStackTraceString(string code)
        {
            var st = new StackTrace(1, true);
            var f = st.FrameCount > 0 ? st.GetFrame(0) : null;
            return new ProbeError(code, f?.GetFileName(), f?.GetFileLineNumber() ?? 0, f?.GetMethod()?.Name, st.ToString());
        }

        // g4: throw and catch at the creation site. The caught trace only spans throw..catch, i.e. this method.
        public static ProbeError NewThrow(string code)
        {
            try { throw new ProbeCaptureException(code); }
            catch (ProbeCaptureException e) { return new ProbeError(code, null, 0, null, e.StackTrace); }
        }

        // g5: Unity's own formatter (what Debug.Log would capture).
        public static ProbeError NewUnityTrace(string code)
            => new ProbeError(code, null, 0, null, StackTraceUtility.ExtractStackTrace());

        public override string ToString() => Code;
    }

    public sealed class ProbeCaptureException : Exception
    {
        public ProbeCaptureException(string message) : base(message) { }
    }

    /// <summary>Mechanism f: an exception that is never thrown and reports a stack trace chosen by the library.</summary>
    public sealed class SyntheticTraceException : Exception
    {
        private readonly string _trace;
        public SyntheticTraceException(string message, string trace) : base(message) { _trace = trace; }
        public override string StackTrace => _trace;
    }

    /// <summary>One method per mechanism. Each one logs exactly one Console entry.</summary>
    public static class Log
    {
        // a: baseline
        public static void Plain(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // b: HideInCallstack on the library method
        [HideInCallstack]
        public static void Hidden(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // b2: two hidden library frames (public API -> internal helper)
        [HideInCallstack]
        public static void HiddenNested(string message, Object context)
        {
            HiddenInner(message, context);
        }

        [HideInCallstack]
        private static void HiddenInner(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // b3: hidden public API calling a helper that is NOT hidden (a common mistake)
        [HideInCallstack]
        public static void HiddenOuterOnly(string message, Object context)
        {
            NotHiddenInner(message, context);
        }

        private static void NotHiddenInner(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // c1: [StackTraceHidden] (.NET 6+ type on Unity 7; a same-named polyfill on Unity 6)
        [StackTraceHidden]
        public static void StackTraceHiddenAttr(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // c2
        [DebuggerHidden]
        public static void DebuggerHiddenAttr(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // c3
        [DebuggerStepThrough]
        public static void DebuggerStepThroughAttr(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // c4
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Inlined(string message, Object context)
        {
            Debug.LogError(message, context);
        }

        // d: no captured stack trace; the message itself may carry a synthetic frame
        public static void NoStacktrace(string message, Object context)
        {
            Debug.LogFormat(LogType.Error, LogOption.NoStacktrace, context, "{0}", message);
        }

        // d (variant): synthetic frame in the message but Unity's own trace kept
        [HideInCallstack]
        public static void WithStacktraceHidden(string message, Object context)
        {
            Debug.LogFormat(LogType.Error, LogOption.None, context, "{0}", message);
        }

        // x: diagnostics for the frame the Console picks
        public static void FormatPlain(string message, Object context)
        {
            Debug.LogFormat(LogType.Error, LogOption.None, context, "{0}", message);
        }

        [HideInCallstack]
        public static void ErrorFormatHidden(string message, Object context)
        {
            Debug.LogErrorFormat(context, "{0}", message);
        }

        [HideInCallstack]
        public static void LoggerHidden(string message, Object context)
        {
            Debug.unityLogger.Log(LogType.Error, (object)message, context);
        }

        // f: Debug.LogException with an exception that was never thrown
        public static void Exception(Exception exception, Object context)
        {
            Debug.LogException(exception, context);
        }

        [HideInCallstack]
        public static void ExceptionHidden(Exception exception, Object context)
        {
            Debug.LogException(exception, context);
        }

        // The scenario of the assignment: error created in one place, logged elsewhere.
        // Logged entry = message + "created at" information; the Console's own trace starts at the LogIfFailed caller.
        [HideInCallstack]
        public static void LogIfFailed(ProbeError error, Object context)
        {
            if (error == null) return;
            Debug.LogError(error.Code + "\n(created at " + error.File + ":" + error.Line + " in " + error.Member + ")", context);
        }

        // h: like LogIfFailed, but in the Editor it also records "this call site logged an error created there",
        // so that an [OnOpenAsset] handler (ProbeLibEditor.cs) can send the Console's double-click on to the creation site.
        [HideInCallstack]
        public static void LogIfFailedRedirectable(ProbeError error, Object context,
            [CallerFilePath] string callFile = "", [CallerLineNumber] int callLine = 0)
        {
            if (error == null) return;
#if UNITY_EDITOR
            OpenRedirects.Register(callFile, callLine, error.File, error.Line);
#endif
            Debug.LogError(error.Code + "\n(created at " + error.File + ":" + error.Line + " in " + error.Member + ")", context);
        }

        // Where does [CallerFilePath] point inside this copy of the library? (mechanism g, string data)
        // The attribute is evaluated at the call site, so the call has to be made from inside this file.
        public static string OwnCallerFilePath() => CallerFile();
        private static string CallerFile([CallerFilePath] string file = "") => file;

        // A frame of this copy as System.Diagnostics sees it (file name in the PDB).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static string OwnFrameFile() => new StackFrame(0, true).GetFileName();
    }
}

namespace ProbeLib.LIBID
{
#if UNITY_EDITOR
    /// <summary>Editor-only table: (absolute file, line) of a LogIfFailedRedirectable call -> where the error was created.</summary>
    public static class OpenRedirects
    {
        private static readonly System.Collections.Generic.Dictionary<string, (string file, int line)> s_Map =
            new System.Collections.Generic.Dictionary<string, (string file, int line)>();

        public static void Register(string callFile, int callLine, string targetFile, int targetLine)
        {
            lock (s_Map) s_Map[Key(callFile, callLine)] = (targetFile, targetLine);
        }

        public static bool TryGet(string absoluteFile, int line, out string targetFile, out int targetLine)
        {
            lock (s_Map)
            {
                if (s_Map.TryGetValue(Key(absoluteFile, line), out var t)) { targetFile = t.file; targetLine = t.line; return true; }
            }
            targetFile = null; targetLine = 0; return false;
        }

        public static void Clear() { lock (s_Map) s_Map.Clear(); }

        private static string Key(string file, int line) => (file ?? "").Replace('\\', '/') + ":" + line;
    }
#endif

    /// <summary>Mechanism i: a log handler a library could install on Debug.unityLogger. It forwards to Unity's handler.</summary>
    public sealed class ForwardingLogHandler : ILogHandler
    {
        private readonly ILogHandler _inner;
        public ForwardingLogHandler(ILogHandler inner) { _inner = inner; }
        public void LogFormat(LogType logType, Object context, string format, params object[] args) => _inner.LogFormat(logType, context, format, args);
        public void LogException(Exception exception, Object context) => _inner.LogException(exception, context);
    }

    /// <summary>Same, with [HideInCallstack] on both members.</summary>
    public sealed class HiddenForwardingLogHandler : ILogHandler
    {
        private readonly ILogHandler _inner;
        public HiddenForwardingLogHandler(ILogHandler inner) { _inner = inner; }
        [HideInCallstack] public void LogFormat(LogType logType, Object context, string format, params object[] args) => _inner.LogFormat(logType, context, format, args);
        [HideInCallstack] public void LogException(Exception exception, Object context) => _inner.LogException(exception, context);
    }
}

#if !UNITY_7000_0_OR_NEWER
namespace System.Diagnostics
{
    // Polyfill for Unity 6 (.NET Standard 2.1 profile has no StackTraceHiddenAttribute). Only the name matches.
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Struct, Inherited = false)]
    internal sealed class StackTraceHiddenAttribute : Attribute { }
}
#endif
