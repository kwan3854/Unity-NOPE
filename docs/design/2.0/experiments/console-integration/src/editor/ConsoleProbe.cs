// Editor probe. Emits one Console entry per mechanism, reads it back through the internal UnityEditor.LogEntries API
// (what the Console window itself calls), then asks the Console to "double-click" it (LogEntries.RowGotDoubleClicked)
// and records where the open request goes. Nothing is opened for real: an [OnOpenAsset] recorder that runs first
// returns true, and the code editor that native code falls back to (Unity.CodeEditor.CodeEditor.m_CurrentEditor)
// is swapped in memory for a recorder. Console flags are saved and restored.
//
//   Unity -batchmode -nographics -projectPath <p> -executeMethod Probe.EditorSide.ConsoleProbe.Run -probeOut <dir> -probeLabel <name>
//   (without -quit: the probe runs over several editor updates and exits by itself)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Game;
using Unity.CodeEditor;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using A = ProbeLib.Assets;
using F = ProbeLib.File;

namespace Probe.EditorSide
{
    // ---------------------------------------------------------------- recorders
    public static class OpenRecorder
    {
        public static bool Capturing;
        public static readonly List<string> Events = new List<string>();

#if UNITY_7000_0_OR_NEWER
        [OnOpenAsset(-1000)]
        private static bool OnOpen(EntityId id, int line, int column)
        {
            if (!Capturing) return false;
            var o = EditorUtility.EntityIdToObject(id);
            Events.Add("OnOpenAsset|" + AssetDatabase.GetAssetPath(o) + "|" + line + "|" + column + "|" + (o == null ? "null" : o.GetType().Name));
            return true;
        }
#else
        [OnOpenAsset(-1000)]
        private static bool OnOpen(int id, int line, int column)
        {
            if (!Capturing) return false;
            var o = EditorUtility.InstanceIDToObject(id);
            Events.Add("OnOpenAsset|" + AssetDatabase.GetAssetPath(o) + "|" + line + "|" + column + "|" + (o == null ? "null" : o.GetType().Name));
            return true;
        }
#endif
    }

    /// <summary>Stands in for the user's code editor while the probe runs (native code calls CodeEditor.OpenProject for files that are not assets).</summary>
    public sealed class RecordingCodeEditor : IExternalCodeEditor
    {
        public CodeEditor.Installation[] Installations => new CodeEditor.Installation[0];
        public bool TryGetInstallationForPath(string editorPath, out CodeEditor.Installation installation) { installation = default; return false; }
        public void OnGUI() { }
        public void SyncIfNeeded(string[] a, string[] d, string[] m, string[] mf, string[] i) { }
        public void SyncAll() { }
        public void Initialize(string editorInstallationPath) { }
        public bool OpenProject(string filePath = "", int line = -1, int column = -1)
        {
            OpenRecorder.Events.Add("CodeEditor.OpenProject|" + filePath + "|" + line + "|" + column);
            return true;
        }
    }

    // ---------------------------------------------------------------- reflection on the Console internals
    internal static class Internals
    {
        public const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        public static readonly Type LogEntries = FindType("UnityEditor.LogEntries");
        public static readonly Type LogEntry = FindType("UnityEditor.LogEntry");
        public static readonly Type ConsoleWindow = FindType("UnityEditor.ConsoleWindow");

        public static Type FindType(string name)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }

        public static object Call(Type t, string name, params object[] args)
        {
            var m = t.GetMethods(Any).First(x => x.Name == name && x.GetParameters().Length == args.Length);
            return m.Invoke(null, args);
        }

        public static int ConsoleFlags
        {
            get => (int)LogEntries.GetProperty("consoleFlags", Any).GetValue(null);
            set => LogEntries.GetProperty("consoleFlags", Any).SetValue(null, value);
        }

        public static string IdFieldName => LogEntry.GetField("instanceID", Any) != null ? "instanceID" : "entityId";
    }

    public sealed class EntryInfo
    {
        public int Row;
        public string Message, File, Id;
        public int Line, Column, Mode, CallstackStart;
    }

    // ---------------------------------------------------------------- the probe
    public static class ConsoleProbe
    {
        private sealed class Case
        {
            public string Id, Mechanism, Lib;
            public Func<Object, Site> Emit;        // returns the call site in user code
            public Action Pre, Post;
            public string HyperlinkHref; public int HyperlinkLine;   // e: simulate a click on this link
            public string Token;                   // text that identifies the entry
            public int CreateLine;                 // creation line if not SaveGame.Load()
        }

        private static IEnumerator<object> s_Steps;
        private static string s_Out, s_Label;
        private static readonly StringBuilder s_Tsv = new StringBuilder();
        private static readonly StringBuilder s_Detail = new StringBuilder();
        private static int s_SavedFlags;
        private static string s_SavedFilter;
        private static object s_SavedCodeEditor;
        private static FieldInfo s_CodeEditorField;
        private static string s_LastCondition, s_LastStack;
        private static GameObject s_Context;
        private static string s_ProjectRoot;
        private static readonly List<string> s_ManagedDoubleClicks = new List<string>();

        public static void Run()
        {
            s_Out = Arg("-probeOut") ?? "probe-out";
            s_Label = Arg("-probeLabel") ?? "editor";
            Directory.CreateDirectory(s_Out);
            s_ProjectRoot = Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
            s_Steps = Steps().GetEnumerator();
            EditorApplication.update += Tick;
            Debug.Log("ConsoleProbe started, batchmode=" + Application.isBatchMode);
        }

        private static int s_Ticks;
        private static void Tick()
        {
            s_Ticks++;
            try
            {
                if (!s_Steps.MoveNext()) Finish(0);
            }
            catch (Exception e)
            {
                s_Detail.AppendLine("PROBE FAILED: " + e);
                Finish(2);
            }
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            Restore();
            File.WriteAllText(Path.Combine(s_Out, "editor-" + s_Label + ".tsv"), s_Tsv.ToString());
            File.WriteAllText(Path.Combine(s_Out, "editor-" + s_Label + "-detail.txt"), s_Detail.ToString());
            Debug.Log("ConsoleProbe finished with code " + code);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-probeStay") < 0) EditorApplication.Exit(code);
        }

        private static void Restore()
        {
            OpenRecorder.Capturing = false;
            F.Editor.ConsoleRedirect.Enabled = false;
            try { Internals.ConsoleFlags = s_SavedFlags; } catch { }
            try { if (s_SavedFilter != null) Internals.Call(Internals.LogEntries, "SetFilteringText", s_SavedFilter); } catch { }
            try { if (s_CodeEditorField != null) s_CodeEditorField.SetValue(CodeEditor.Editor, s_SavedCodeEditor); } catch { }
            Application.logMessageReceived -= OnLog;
            Debug.unityLogger.logHandler = s_OriginalHandler ?? Debug.unityLogger.logHandler;
        }

        private static ILogHandler s_OriginalHandler;

        private static void OnLog(string condition, string stack, LogType type)
        {
            if (condition != null && condition.StartsWith("ConsoleProbe")) return;
            s_LastCondition = condition; s_LastStack = stack;
        }

        private static IEnumerable<object> Steps()
        {
            yield return null;
            Header();

            // Save and set console state: all levels visible, no collapse, no filter. Restored in Finish().
            s_SavedFlags = Internals.ConsoleFlags;
            s_SavedFilter = (string)Internals.Call(Internals.LogEntries, "GetFilteringText");
            int flags = s_SavedFlags;
            flags &= ~(1 << 0);                         // Collapse off
            flags |= (1 << 7) | (1 << 8) | (1 << 9);    // LogLevelLog | LogLevelWarning | LogLevelError
            Internals.ConsoleFlags = flags;
            Internals.Call(Internals.LogEntries, "SetFilteringText", "");
            s_Detail.AppendLine("consoleFlags saved=0x" + s_SavedFlags.ToString("X") + " probe=0x" + flags.ToString("X"));

            // Swap the code editor in memory only (no EditorPrefs change).
            s_CodeEditorField = typeof(CodeEditor).GetField("m_CurrentEditor", Internals.Any);
            s_SavedCodeEditor = s_CodeEditorField.GetValue(CodeEditor.Editor);
            s_CodeEditorField.SetValue(CodeEditor.Editor, new RecordingCodeEditor());

            s_OriginalHandler = Debug.unityLogger.logHandler;
            Application.logMessageReceived += OnLog;
            s_Context = new GameObject("SaveSystem");
            s_Detail.AppendLine("context=" + ContextId(s_Context));
            SubscribeManagedDoubleClick();

            CallerPaths();

            foreach (var c in Cases())
            {
                RunCase(c, stripFlag: false);
                yield return null;
                LateEvents(c);
                yield return null;
            }
            // b and the scenario once more with the Console's "Strip logging callstack" flag on
            foreach (var c in Cases().Where(x => x.Mechanism.StartsWith("b") || x.Id.StartsWith("s.") || x.Id == "a.file"))
            {
                c.Id += "+strip";
                RunCase(c, stripFlag: true);
                yield return null;
                LateEvents(c);
                yield return null;
            }

            yield return null;
            CaptureCost();
        }

        private static void Header()
        {
            s_Detail.AppendLine("# ConsoleProbe " + s_Label);
            s_Detail.AppendLine("unity=" + Application.unityVersion + " framework=" + RuntimeInformation.FrameworkDescription
                                + " batchmode=" + Application.isBatchMode + " graphics=" + SystemInfo.graphicsDeviceType);
            s_Detail.AppendLine("project=" + s_ProjectRoot + " currentDirectory=" + Directory.GetCurrentDirectory());
            s_Detail.AppendLine("LogEntry fields: " + string.Join(", ", Internals.LogEntry.GetFields(Internals.Any).Select(f => f.FieldType.Name + " " + f.Name)));
            s_Detail.AppendLine("LogEntries methods: " + string.Join(", ", Internals.LogEntries.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Select(m => m.Name).Distinct()));
            s_Detail.AppendLine("Debug internal log methods: " + string.Join("; ", typeof(Debug).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(m => m.Name.StartsWith("Log")).Select(m => m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)) + ")")));
            try
            {
                var sig = Internals.LogEntries.GetMethod("GetCallstackFormattedSignatureInternal", Internals.Any);
                var hidden = typeof(F.Log).GetMethod("Hidden");
                s_Detail.AppendLine("LogEntries.GetCallstackFormattedSignatureInternal(F.Log.Hidden) = '" + sig.Invoke(null, new object[] { hidden }) + "'"
                                    + " (StripCallstack removes a line only if it contains this text)");
            }
            catch (Exception ex) { s_Detail.AppendLine("GetCallstackFormattedSignatureInternal failed: " + ex.GetBaseException().Message); }
            s_Detail.AppendLine("LogOption values: " + string.Join(", ", Enum.GetNames(typeof(LogOption))));
            s_Detail.AppendLine("StackTraceLogType Error=" + Application.GetStackTraceLogType(LogType.Error) + " Exception=" + Application.GetStackTraceLogType(LogType.Exception)
                                + " Log=" + Application.GetStackTraceLogType(LogType.Log));
            s_Detail.AppendLine();
            s_Tsv.AppendLine("label\tcase\tmechanism\tlib\tstrip_flag\tcall_site\tentry_file\tentry_line\tentry_column\tentry_mode\tcontext_ok\tdouble_click\tdouble_click_target\tdisplayed_first_frame\tdisplayed_first_frame_strip\tnotes");
        }

        private static void CallerPaths()
        {
            s_Detail.AppendLine("## [CallerFilePath] / PDB file names in the Editor");
            s_Detail.AppendLine("caller.Assets/Game\t" + SaveGame.Load().File + ":" + SaveGame.Load().Line);
            s_Detail.AppendLine("caller.lib.Assets\t" + A.Log.OwnCallerFilePath());
            s_Detail.AppendLine("caller.lib.Embedded\t" + ProbeLib.Embedded.Log.OwnCallerFilePath());
            s_Detail.AppendLine("caller.lib.File\t" + F.Log.OwnCallerFilePath());
            s_Detail.AppendLine("caller.lib.Cache\t" + ProbeLib.Cache.Log.OwnCallerFilePath());
            s_Detail.AppendLine("caller.lib.Mapped (csc.rsp -pathmap)\t" + ProbeLib.Mapped.Log.OwnCallerFilePath());
            s_Detail.AppendLine("frame.lib.File\t" + F.Log.OwnFrameFile());
            s_Detail.AppendLine("frame.lib.Cache\t" + ProbeLib.Cache.Log.OwnFrameFile());
            s_Detail.AppendLine("frame.lib.Mapped\t" + ProbeLib.Mapped.Log.OwnFrameFile());
            var g2 = F.ProbeError.NewStackTrace("x");
            s_Detail.AppendLine("g2.firstFrame\t" + g2.File + ":" + g2.Line + " " + g2.Member);
            s_Detail.AppendLine("g4.throwTrace\t" + Esc(F.ProbeError.NewThrow("x").Trace));
            s_Detail.AppendLine("g5.unityTrace\t" + Esc(F.ProbeError.NewUnityTrace("x").Trace));
            s_Detail.AppendLine("Uri.IsWellFormedUriString(abs, Absolute)\t" + Uri.IsWellFormedUriString(SaveGame.Load().File, UriKind.Absolute));
            s_Detail.AppendLine("Uri.IsWellFormedUriString(rel, Absolute)\t" + Uri.IsWellFormedUriString("Assets/Game/SaveGame.cs", UriKind.Absolute));
            s_Detail.AppendLine();
        }

        // ------------------------------------------------------------ the cases
        private static IEnumerable<Case> Cases()
        {
            var create = SaveGame.CreateSite;
            string abs = create.File.Replace('\\', '/');
            string rel = Rel(abs);
            int cl = create.Line;
            string pkgFile = "Packages/com.probe.lib.file/Runtime/ProbeLib.cs";
            string monoLine = "Game.SaveGame:Load () (at " + rel + ":" + cl + ")";
            string monoAbs = "Game.SaveGame:Load () (at " + abs + ":" + cl + ")";
            string monoPkg = "ProbeLib.File.Log:Plain (string,UnityEngine.Object) (at " + pkgFile + ":80)";
            string clrLine = "   at Game.SaveGame.Load() in " + abs + ":line " + cl;
            string clrRel = "   at Game.SaveGame.Load() in " + rel + ":line " + cl;

            // a
            yield return new Case { Id = "a.assets", Mechanism = "a Debug.LogError in library", Lib = "Assets", Emit = c => SaveGame.A_Assets(T("a.assets"), c) };
            yield return new Case { Id = "a.embedded", Mechanism = "a Debug.LogError in library", Lib = "Embedded", Emit = c => SaveGame.A_Embedded(T("a.embedded"), c) };
            yield return new Case { Id = "a.file", Mechanism = "a Debug.LogError in library", Lib = "File", Emit = c => SaveGame.A_File(T("a.file"), c) };
            yield return new Case { Id = "a.cache", Mechanism = "a Debug.LogError in library", Lib = "Cache", Emit = c => SaveGame.A_Cache(T("a.cache"), c) };
            yield return new Case { Id = "a.mapped", Mechanism = "a Debug.LogError in library compiled with csc.rsp -pathmap", Lib = "Mapped", Emit = c => SaveGame.A_Mapped(T("a.mapped"), c) };
            yield return new Case { Id = "a.nullctx", Mechanism = "a Debug.LogError in library, context null", Lib = "File", Emit = c => SaveGame.A_File(T("a.nullctx"), null) };
            // b
            yield return new Case { Id = "b.assets", Mechanism = "b [HideInCallstack]", Lib = "Assets", Emit = c => SaveGame.B_Assets(T("b.assets"), c) };
            yield return new Case { Id = "b.embedded", Mechanism = "b [HideInCallstack]", Lib = "Embedded", Emit = c => SaveGame.B_Embedded(T("b.embedded"), c) };
            yield return new Case { Id = "b.file", Mechanism = "b [HideInCallstack]", Lib = "File", Emit = c => SaveGame.B_File(T("b.file"), c) };
            yield return new Case { Id = "b.cache", Mechanism = "b [HideInCallstack]", Lib = "Cache", Emit = c => SaveGame.B_Cache(T("b.cache"), c) };
            yield return new Case { Id = "b.nested", Mechanism = "b [HideInCallstack] on two library frames", Lib = "File", Emit = c => SaveGame.B_Nested(T("b.nested"), c) };
            yield return new Case { Id = "b.outeronly", Mechanism = "b [HideInCallstack] on the public method only", Lib = "File", Emit = c => SaveGame.B_OuterOnly(T("b.outeronly"), c) };
            // c
            yield return new Case { Id = "c.stacktracehidden", Mechanism = "c [StackTraceHidden]", Lib = "File", Emit = c => SaveGame.C_StackTraceHidden(T("c.stacktracehidden"), c) };
            yield return new Case { Id = "c.debuggerhidden", Mechanism = "c [DebuggerHidden]", Lib = "File", Emit = c => SaveGame.C_DebuggerHidden(T("c.debuggerhidden"), c) };
            yield return new Case { Id = "c.stepthrough", Mechanism = "c [DebuggerStepThrough]", Lib = "File", Emit = c => SaveGame.C_DebuggerStepThrough(T("c.stepthrough"), c) };
            yield return new Case { Id = "c.inlined", Mechanism = "c [MethodImpl(AggressiveInlining)]", Lib = "File", Emit = c => SaveGame.C_Inlined(T("c.inlined"), c) };
            yield return new Case { Id = "c.inlined.assets", Mechanism = "c [MethodImpl(AggressiveInlining)]", Lib = "Assets", Emit = c => SaveGame.C_InlinedAssets(T("c.inlined.assets"), c) };
            // d
            yield return new Case { Id = "d.mono.rel.nostack", Mechanism = "d NoStacktrace + '(at Assets/..:N)' line", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.mono.rel.nostack") + "\n" + monoLine, c) };
            yield return new Case { Id = "d.mono.rel.withstack", Mechanism = "d same line, Unity trace kept ([HideInCallstack])", Lib = "File", Emit = c => SaveGame.D_WithStacktrace(T("d.mono.rel.withstack") + "\n" + monoLine, c) };
            yield return new Case { Id = "d.mono.abs.nostack", Mechanism = "d NoStacktrace + '(at /abs/..:N)' line", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.mono.abs.nostack") + "\n" + monoAbs, c) };
            yield return new Case { Id = "d.mono.pkg.nostack", Mechanism = "d NoStacktrace + '(at Packages/..:N)' line", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.mono.pkg.nostack") + "\n" + monoPkg, c) };
            yield return new Case { Id = "d.clr.abs.nostack", Mechanism = "d NoStacktrace + '   at X() in /abs:line N'", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.clr.abs.nostack") + "\n" + clrLine, c) };
            yield return new Case { Id = "d.clr.rel.nostack", Mechanism = "d NoStacktrace + '   at X() in Assets/..:line N'", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.clr.rel.nostack") + "\n" + clrRel, c) };
            yield return new Case { Id = "d.mono.rel.firstline", Mechanism = "d NoStacktrace, frame on the first (message) line", Lib = "File", Emit = c => SaveGame.D_NoStacktrace(T("d.mono.rel.firstline") + " " + monoLine, c) };
            // e
            yield return new Case { Id = "e.href.rel", Mechanism = "e <a href=\"Assets/..\" line=N>", Lib = "File", HyperlinkHref = rel, HyperlinkLine = cl,
                Emit = c => SaveGame.D_NoStacktrace(T("e.href.rel") + " <a href=\"" + rel + "\" line=\"" + cl + "\">" + rel + ":" + cl + "</a>", c) };
            yield return new Case { Id = "e.href.abs", Mechanism = "e <a href=\"/abs/..\" line=N>", Lib = "File", HyperlinkHref = abs, HyperlinkLine = cl,
                Emit = c => SaveGame.D_NoStacktrace(T("e.href.abs") + " <a href=\"" + abs + "\" line=\"" + cl + "\">" + rel + ":" + cl + "</a>", c) };
            yield return new Case { Id = "e.href.pkg", Mechanism = "e <a href=\"Packages/..\" line=N>", Lib = "File", HyperlinkHref = pkgFile, HyperlinkLine = 80,
                Emit = c => SaveGame.D_NoStacktrace(T("e.href.pkg") + " <a href=\"" + pkgFile + "\" line=\"80\">" + pkgFile + ":80</a>", c) };
            yield return new Case { Id = "e.href.withstack", Mechanism = "e <a href> in a normal LogError (trace kept, [HideInCallstack])", Lib = "File", HyperlinkHref = rel, HyperlinkLine = cl,
                Emit = c => SaveGame.D_WithStacktrace(T("e.href.withstack") + " <a href=\"" + rel + "\" line=\"" + cl + "\">" + rel + ":" + cl + "</a>", c) };
            // f
            yield return new Case { Id = "f.exc.mono", Mechanism = "f LogException, StackTrace override (mono format)", Lib = "File", Emit = c => SaveGame.F_Exception(T("f.exc.mono"), monoLine, c) };
            yield return new Case { Id = "f.exc.clr", Mechanism = "f LogException, StackTrace override (CoreCLR format)", Lib = "File", Emit = c => SaveGame.F_Exception(T("f.exc.clr"), clrLine, c) };
            yield return new Case { Id = "f.exc.mono.hidden", Mechanism = "f same, LogException in a [HideInCallstack] method", Lib = "File", Emit = c => SaveGame.F_ExceptionHidden(T("f.exc.mono.hidden"), monoLine, c) };
            // scenario
            yield return new Case { Id = "s.LogIfFailed", Mechanism = "scenario: [HideInCallstack] LogIfFailed, error created elsewhere", Lib = "File", Token = "Save.Corrupt\n(created at",
                Emit = c => SaveGame.S_LogIfFailed(c) };
            // h
            yield return new Case { Id = "h.redirect", Mechanism = "h [OnOpenAsset] redirect to the creation site", Lib = "File", Token = "Save.Corrupt\n(created at",
                Pre = () => { F.OpenRedirects.Clear(); F.Editor.ConsoleRedirect.Enabled = true; }, Post = () => F.Editor.ConsoleRedirect.Enabled = false,
                Emit = c => SaveGame.H_Redirectable(c) };
            yield return new Case { Id = "h.sameline.other", Mechanism = "h redirect active, a different entry logged from the same line", Lib = "File", Token = "h.sameline.other",
                Pre = () => { F.OpenRedirects.Clear(); F.Editor.ConsoleRedirect.Enabled = true; }, Post = () => F.Editor.ConsoleRedirect.Enabled = false,
                Emit = c => SaveGame.H_SameLineOther(T("h.sameline.other"), c) };
            // i
            yield return new Case { Id = "i.handler.forwarding", Mechanism = "i custom ILogHandler (forwarding) + user Debug.LogError", Lib = "File",
                Pre = () => Debug.unityLogger.logHandler = new F.ForwardingLogHandler(s_OriginalHandler), Post = () => Debug.unityLogger.logHandler = s_OriginalHandler,
                Emit = c => SaveGame.I_UserLogError(T("i.handler.forwarding"), c) };
            yield return new Case { Id = "i.handler.hidden", Mechanism = "i custom ILogHandler with [HideInCallstack] + user Debug.LogError", Lib = "File",
                Pre = () => Debug.unityLogger.logHandler = new F.HiddenForwardingLogHandler(s_OriginalHandler), Post = () => Debug.unityLogger.logHandler = s_OriginalHandler,
                Emit = c => SaveGame.I_UserLogError(T("i.handler.hidden"), c) };
            // r: the recommended recipe
            int rl = SaveGame.LoadR().Error.Line;
            yield return new Case { Id = "r.recipe", Mechanism = "recipe: [HideInCallstack] LogIfFailed -> hidden Emit -> Debug.LogError + <a href> to the creation site", Lib = "File/Recipe",
                Token = "Save.Corrupt\n(created in LoadR", HyperlinkHref = rel, HyperlinkLine = rl, CreateLine = rl, Emit = c => SaveGame.R_Recipe(c) };

            // x: which frame does the Console pick? (diagnostics for the d/e "withstack" rows)
            yield return new Case { Id = "x.user.logformat", Mechanism = "x user code calls Debug.LogFormat(LogType, LogOption.None, ..)", Lib = "-", Emit = c => SaveGame.X_UserLogFormat(T("x.user.logformat"), c) };
            yield return new Case { Id = "x.lib.logformat.plain", Mechanism = "x library (not hidden) calls Debug.LogFormat(LogType, LogOption.None, ..)", Lib = "File", Emit = c => SaveGame.X_LibFormatPlain(T("x.lib.logformat.plain"), c) };
            yield return new Case { Id = "x.lib.logerrorformat.hidden", Mechanism = "x [HideInCallstack] library calls Debug.LogErrorFormat", Lib = "File", Emit = c => SaveGame.X_LibErrorFormatHidden(T("x.lib.logerrorformat.hidden"), c) };
            yield return new Case { Id = "x.lib.unitylogger.hidden", Mechanism = "x [HideInCallstack] library calls Debug.unityLogger.Log", Lib = "File", Emit = c => SaveGame.X_LibLoggerHidden(T("x.lib.unitylogger.hidden"), c) };
            yield return new Case { Id = "x.lib.logerror.hidden.framemsg", Mechanism = "x [HideInCallstack] Debug.LogError, message has a '(at ..)' line", Lib = "File", Emit = c => SaveGame.B_File(T("x.lib.logerror.hidden.framemsg") + "\n" + monoLine, c) };
            yield return new Case { Id = "x.lib.logerror.plain.framemsg", Mechanism = "x Debug.LogError (not hidden), message has a '(at ..)' line", Lib = "File", Emit = c => SaveGame.A_File(T("x.lib.logerror.plain.framemsg") + "\n" + monoLine, c) };

            // k: internal APIs, by reflection
            yield return new Case { Id = "k.LogCompilerMessage", Mechanism = "k internal Debug.LogCompilerMessage(msg, file, line, col, .., instanceId)", Lib = "(reflection)",
                Post = () =>
                {
                    Internals.Call(Internals.LogEntries, "Clear");
                    int left = ReadEntries().Count(x => x.Message != null && x.Message.Contains("[k.LogCompilerMessage]"));
                    s_Detail.AppendLine("k.LogCompilerMessage: rows left after LogEntries.Clear(): " + left);
                    int errors = 0, warnings = 0, logs = 0;
                    var counts = Internals.LogEntries.GetMethod("GetCountsByType", Internals.Any);
                    var a = new object[] { errors, warnings, logs };
                    counts.Invoke(null, a);
                    s_Detail.AppendLine("k.LogCompilerMessage: GetCountsByType after Clear: errors=" + a[0] + " warnings=" + a[1] + " logs=" + a[2]
                                        + "; EditorUtility.scriptCompilationFailed=" + EditorUtility.scriptCompilationFailed);
                },
                Emit = c => { InternalLogCompilerMessage(T("k.LogCompilerMessage"), rel, cl, c); return SaveGame.Here(); } };
            yield return new Case { Id = "k.AddMessageWithDoubleClickCallback", Mechanism = "k internal LogEntries.AddMessageWithDoubleClickCallback + ConsoleWindow.entryWithManagedCallbackDoubleClicked", Lib = "(reflection)",
                Emit = c => { InternalAddMessageWithCallback(T("k.AddMessageWithDoubleClickCallback"), rel, c); return SaveGame.Here(); } };
        }

        private static string T(string id) => "[" + id + "] Save.Corrupt";

        private static void RunCase(Case c, bool stripFlag)
        {
            int flags = Internals.ConsoleFlags;
            Internals.ConsoleFlags = stripFlag ? (flags | (1 << 14)) : (flags & ~(1 << 14));
            Internals.Call(Internals.LogEntries, "Clear");
            s_LastCondition = s_LastStack = null;
            OpenRecorder.Events.Clear();
            s_ManagedDoubleClicks.Clear();
            F.Editor.ConsoleRedirect.LastDecision = "";

            c.Pre?.Invoke();
            Site site;
            try { site = c.Emit(s_Context); }
            finally { /* Post runs after the double-click: the redirect must still be enabled then */ }
            string condition = s_LastCondition, stack = s_LastStack;

            string token = c.Token ?? "[" + c.Id.Replace("+strip", "") + "]";
            var entries = ReadEntries();
            var e = entries.LastOrDefault(x => x.Message != null && x.Message.Contains(token));
            string callSite = Rel(site.File) + ":" + site.Line;
            var notes = new List<string>();
            string click = "", target = "", disp = "", dispStrip = "";
            bool ctxOk = false;

            if (e == null)
            {
                notes.Add("entry not found among " + entries.Count + " rows");
            }
            else
            {
                ctxOk = e.Id == ContextId(s_Context);
                disp = FirstFrame(Displayed(e, false));
                dispStrip = FirstFrame(Displayed(e, true));

                OpenRecorder.Capturing = true;
                try { Internals.Call(Internals.LogEntries, "RowGotDoubleClicked", e.Row); }
                finally { OpenRecorder.Capturing = false; }
                click = string.Join(" ; ", OpenRecorder.Events.Concat(s_ManagedDoubleClicks.Select(x => "managedCallback|" + x)));
                target = Classify(OpenRecorder.Events, s_ManagedDoubleClicks, site, c.CreateLine);
                if (!string.IsNullOrEmpty(F.Editor.ConsoleRedirect.LastDecision)) notes.Add("redirect: " + F.Editor.ConsoleRedirect.LastDecision);

                if (c.HyperlinkHref != null)
                {
                    OpenRecorder.Events.Clear();
                    OpenRecorder.Capturing = true;
                    try { SimulateHyperlinkClick(c.HyperlinkHref, c.HyperlinkLine); }
                    catch (Exception ex) { notes.Add("hyperlink simulation failed: " + ex.GetBaseException().Message); }
                    finally { OpenRecorder.Capturing = false; }
                    notes.Add("hyperlink click -> " + string.Join(" ; ", OpenRecorder.Events) + " => " + Classify(OpenRecorder.Events, s_ManagedDoubleClicks, site, c.CreateLine)
                              + " (IsWellFormedUriString=" + Uri.IsWellFormedUriString(c.HyperlinkHref.Replace('\\', '/'), UriKind.Absolute) + ")");
                }
            }
            c.Post?.Invoke();
            Internals.ConsoleFlags = flags;
            OpenRecorder.Events.Clear();

            s_Tsv.Append(s_Label).Append('\t').Append(c.Id).Append('\t').Append(c.Mechanism).Append('\t').Append(c.Lib).Append('\t').Append(stripFlag ? "on" : "off").Append('\t')
                .Append(callSite).Append('\t').Append(e?.File).Append('\t').Append(e?.Line).Append('\t').Append(e?.Column).Append('\t')
                .Append(e == null ? "" : "0x" + e.Mode.ToString("X")).Append('\t').Append(ctxOk ? "yes" : "no (" + e?.Id + ")").Append('\t')
                .Append(click).Append('\t').Append(target).Append('\t').Append(disp).Append('\t').Append(dispStrip).Append('\t').Append(string.Join(" | ", notes)).AppendLine();

            s_Detail.AppendLine("### " + c.Id + (stripFlag ? " (strip flag on)" : "") + " — " + c.Mechanism + " — lib " + c.Lib);
            s_Detail.AppendLine("call site: " + callSite + "   creation site: " + Rel(SaveGame.CreateSite.File) + ":" + SaveGame.CreateSite.Line);
            if (e != null)
            {
                s_Detail.AppendLine("entry.file=" + e.File + " line=" + e.Line + " column=" + e.Column + " mode=0x" + e.Mode.ToString("X") + " (" + ModeNames(e.Mode) + ") "
                                    + Internals.IdFieldName + "=" + e.Id + " context=" + ContextId(s_Context) + " callstackTextStartUTF16=" + e.CallstackStart);
                s_Detail.AppendLine("entry.message (raw, as stored):");
                s_Detail.AppendLine(Indent(e.Message));
                s_Detail.AppendLine("displayed in the detail pane, strip flag off:");
                s_Detail.AppendLine(Indent(Displayed(e, false)));
                s_Detail.AppendLine("displayed in the detail pane, strip flag on:");
                s_Detail.AppendLine(Indent(Displayed(e, true)));
            }
            s_Detail.AppendLine("logMessageReceived condition: " + Esc(condition));
            s_Detail.AppendLine("logMessageReceived stackTrace: " + Esc(stack));
            s_Detail.AppendLine("double-click: " + click + " => " + target);
            foreach (var n in notes) s_Detail.AppendLine("note: " + n);
            s_Detail.AppendLine();
        }

        private static void LateEvents(Case c)
        {
            if (OpenRecorder.Events.Count == 0) return;
            s_Detail.AppendLine("late events after " + c.Id + ": " + string.Join(" ; ", OpenRecorder.Events));
            OpenRecorder.Events.Clear();
        }

        private static string Classify(List<string> events, List<string> managed, Site site, int createLine = 0)
        {
            if (managed.Count > 0) return "managed callback";
            if (events.Count == 0) return "nothing opened";
            var last = events[events.Count - 1].Split('|');
            string path = Rel(last[1]);
            int line = int.TryParse(last[2], out int l) ? l : -999;
            int created = createLine != 0 ? createLine : SaveGame.CreateSite.Line;
            string where;
            if (path.EndsWith("Game/SaveGame.cs") && line == site.Line) where = "call site";
            else if (path.EndsWith("Game/SaveGame.cs") && line == created) where = "creation site";
            else if (path.Contains("ProbeLib") || path.Contains("com.probe.lib")) where = "library";
            else if (path.EndsWith("Game/SaveGame.cs")) where = "user file, other line";
            else where = "other";
            return where + " (" + path + ":" + line + (events.Count > 1 ? ", " + events.Count + " events" : "") + ")";
        }

        // ------------------------------------------------------------ Console internals
        private static List<EntryInfo> ReadEntries()
        {
            var list = new List<EntryInfo>();
            int n = (int)Internals.Call(Internals.LogEntries, "StartGettingEntries");
            try
            {
                var get = Internals.LogEntries.GetMethod("GetEntryInternal", Internals.Any);
                for (int i = 0; i < n; i++)
                {
                    object le = Activator.CreateInstance(Internals.LogEntry, true);
                    get.Invoke(null, new object[] { i, le });
                    list.Add(new EntryInfo
                    {
                        Row = i,
                        Message = (string)Field(le, "message"),
                        File = (string)Field(le, "file"),
                        Line = (int)Field(le, "line"),
                        Column = (int)Field(le, "column"),
                        Mode = (int)Field(le, "mode"),
                        Id = Field(le, Internals.IdFieldName)?.ToString(),
                        CallstackStart = (int)Field(le, "callstackTextStartUTF16"),
                    });
                }
            }
            finally { Internals.Call(Internals.LogEntries, "EndGettingEntries"); }
            return list;
        }

        private static object Field(object o, string name) => Internals.LogEntry.GetField(name, Internals.Any)?.GetValue(o);

        private static object s_HideMethods, s_HideRegex;

        /// <summary>What ConsoleWindow.StacktraceWithHyperlinks renders in the lower pane, with the strip flag off or on.</summary>
        private static string Displayed(EntryInfo e, bool strip)
        {
            var cw = Internals.ConsoleWindow;
            if (s_HideMethods == null)
            {
                object tuple = cw.GetMethod("InitializeHideInCallstackMethodsCache", Internals.Any).Invoke(null, null);
                s_HideMethods = tuple.GetType().GetField("Item1").GetValue(tuple);
                s_HideRegex = tuple.GetType().GetField("Item2").GetValue(tuple);
                cw.GetField("s_MethodsToHideInCallstack", Internals.Any).SetValue(null, s_HideMethods);
                cw.GetField("s_GenericMethodSignatureRegex", Internals.Any).SetValue(null, s_HideRegex);
            }
            var modeType = cw.GetNestedType("Mode", Internals.Any);
            int start = Math.Max(0, Math.Min(e.CallstackStart, e.Message.Length));
            string s = (string)cw.GetMethod("StacktraceWithHyperlinks", Internals.Any)
                .Invoke(null, new object[] { e.Message, start, strip, Enum.ToObject(modeType, e.Mode) });
            // keep the link target, drop the colour markup
            s = Regex.Replace(s, "<color=[^>]*>", "");
            s = s.Replace("</color>", "");
            return s;
        }

        private static string FirstFrame(string displayed)
        {
            // first line after the message that looks like a frame
            foreach (var line in displayed.Split('\n'))
            {
                if (line.Contains("(at ") || line.Contains(" in ") && line.Contains(":line ") || line.Contains("<link="))
                    return line.Trim();
            }
            return "(no frame with a location)";
        }

        private static void SimulateHyperlinkClick(string href, int line)
        {
            // What EditorGUI does after TextCore reports a click on <a href="..." line="...">: build the attribute
            // dictionary with s_ATagRegex, raise EditorGUI.hyperLinkClicked; Unity's own handler is
            // EditorGUI_OpenFileOnHyperLinkClicked -> LogEntries.OpenFileOnSpecificLineAndColumn(path, line, -1).
            var argsType = Internals.FindType("UnityEditor.HyperLinkClickedEventArgs");
            var data = new Dictionary<string, string>();
            var aTag = (Regex)typeof(EditorGUI).GetField("s_ATagRegex", Internals.Any).GetValue(null);
            string link = "href=\"" + href + "\" line=\"" + line + "\"";
            int endPrev = 0;
            foreach (Match m in aTag.Matches(link))
            {
                string namePart = link.Substring(endPrev, (m.Index - 2) - endPrev);
                string name = namePart.Substring(namePart.LastIndexOf(' ') + 1);
                data.Add(name, m.Value);
                endPrev = m.Index + m.Value.Length + 1;
            }
            var ctor = argsType.GetConstructors(Internals.Any).First(x => x.GetParameters().Length == 1);
            object args = ctor.Invoke(new object[] { data });
            var handler = typeof(EditorGUI).GetMethod("EditorGUI_OpenFileOnHyperLinkClicked", Internals.Any);
            handler.Invoke(null, new object[] { null, args });
        }

        private static void InternalLogCompilerMessage(string message, string file, int line, Object context)
        {
            var m = typeof(Debug).GetMethod("LogCompilerMessage", BindingFlags.Static | BindingFlags.NonPublic);
            var ps = m.GetParameters();
            object id = ps[7].ParameterType == typeof(int) ? (object)ContextIntId(context) : ContextEntityId(context);
            m.Invoke(null, new object[] { message, file, line, 1, true, true, 0, id });
        }

        private static void InternalAddMessageWithCallback(string message, string file, Object context)
        {
            object le = Activator.CreateInstance(Internals.LogEntry, true);
            Internals.LogEntry.GetField("message", Internals.Any).SetValue(le, message);
            Internals.LogEntry.GetField("file", Internals.Any).SetValue(le, file);
            Internals.LogEntry.GetField("mode", Internals.Any).SetValue(le, 1 << 8); // ScriptingError
            var idField = Internals.LogEntry.GetField(Internals.IdFieldName, Internals.Any);
            idField.SetValue(le, idField.FieldType == typeof(int) ? (object)ContextIntId(context) : ContextEntityId(context));
            Internals.Call(Internals.LogEntries, "AddMessageWithDoubleClickCallback", le);
        }

        private static void SubscribeManagedDoubleClick()
        {
            var ev = Internals.ConsoleWindow.GetEvent("entryWithManagedCallbackDoubleClicked", Internals.Any);
            if (ev == null) { s_Detail.AppendLine("entryWithManagedCallbackDoubleClicked: not found"); return; }
            var p = Expression.Parameter(Internals.LogEntry, "entry");
            var body = Expression.Call(typeof(ConsoleProbe).GetMethod(nameof(OnManagedDoubleClick), BindingFlags.Static | BindingFlags.NonPublic),
                Expression.Convert(p, typeof(object)));
            var del = Expression.Lambda(ev.EventHandlerType, body, p).Compile();
            ev.GetAddMethod(true).Invoke(null, new object[] { del });
        }

        private static void OnManagedDoubleClick(object entry)
        {
            s_ManagedDoubleClicks.Add(Field(entry, "file") + ":" + Field(entry, "line") + " msg=" + Esc(((string)Field(entry, "message") ?? "").Split('\n')[0]));
        }

        // ------------------------------------------------------------ g: capture cost in the Editor
        private static void CaptureCost()
        {
            var cases = Bench.CaptureCases(20000);
            Bench.RunAll(cases, 7);
            File.WriteAllText(Path.Combine(s_Out, "editor-" + s_Label + "-capture-cost.tsv"),
                "# " + Application.unityVersion + " " + RuntimeInformation.FrameworkDescription + " Editor, alloc probe: " + Bench.AllocProbeName + "\n" + Bench.Table(cases, "editor"));
        }

        // ------------------------------------------------------------ helpers
        private static string ContextId(Object o)
        {
#if UNITY_7000_0_OR_NEWER
            return o.GetEntityId().ToString();
#else
            return o.GetInstanceID().ToString();
#endif
        }

        private static int ContextIntId(Object o)
        {
#if UNITY_7000_0_OR_NEWER
            return 0;
#else
            return o.GetInstanceID();
#endif
        }

        private static object ContextEntityId(Object o)
        {
#if UNITY_7000_0_OR_NEWER
            return o.GetEntityId();
#else
            return null;
#endif
        }

        private static string ModeNames(int mode)
        {
            var t = Internals.ConsoleWindow.GetNestedType("Mode", Internals.Any);
            var names = new List<string>();
            foreach (var v in Enum.GetValues(t))
            {
                int b = Convert.ToInt32(v);
                if (b != 0 && (mode & b) == b) names.Add(v.ToString());
            }
            int known = 0; foreach (var v in Enum.GetValues(t)) known |= Convert.ToInt32(v);
            if ((mode & ~known) != 0) names.Add("0x" + (mode & ~known).ToString("X"));
            return string.Join("|", names);
        }

        private static string Rel(string path)
        {
            if (string.IsNullOrEmpty(path)) return path ?? "";
            path = path.Replace('\\', '/');
            return path.StartsWith(s_ProjectRoot) ? path.Substring(s_ProjectRoot.Length) : path;
        }

        private static string Indent(string s) => "    " + (s ?? "(null)").Replace("\n", "\n    ");
        private static string Esc(string s) => s == null ? "(null)" : s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

        private static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}
