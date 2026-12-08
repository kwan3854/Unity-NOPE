// Append-only observation log shared by the Editor driver and the runtime probes.
// One line per observation, flushed (file closed) after every line, because the process may be quitting
// or the scripting domain may be unloading right after the call.
// The sequence number continues across domain reloads: a new domain counts the lines already written.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Lifetimes
{
    public static class L
    {
        public const string Header = "seq\tms\tframe\ttid\tmain\tplaying\tdomain\tsession\tgroup\tcell\tevent\tdetail";

        static readonly object Gate = new object();
        static string s_path;
        static bool s_resolved;
        static long s_seq = -1;
        static int s_frame = -1;
        static int s_playing = -1;
        static int s_inWrite;

        /// <summary>Changes whenever the scripting domain (Mono) or the code generation (CoreCLR) is new.</summary>
        public static readonly string Domain = Guid.NewGuid().ToString("N").Substring(0, 6);

        public static volatile int MainThreadId = -1;
        public static volatile string Session = "?";

        public static string LogPath
        {
            get
            {
                if (!s_resolved)
                {
                    s_resolved = true;
                    string[] args = Environment.GetCommandLineArgs();
                    for (int i = 0; i < args.Length - 1; i++)
                        if (args[i] == "-lifetimesLog") s_path = Path.GetFullPath(args[i + 1]);
                }
                return s_path;
            }
        }

        public static bool Enabled => LogPath != null;
        public static bool OnMain => Thread.CurrentThread.ManagedThreadId == MainThreadId;

        public static double Ms => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

        public static void W(string group, string cell, string evt, string detail = "")
        {
            string path = LogPath;
            if (path == null) return;
            int tid = Thread.CurrentThread.ManagedThreadId;
            bool main = tid == MainThreadId;
            string frame, playing;
            if (main)
            {
                try
                {
                    s_frame = Time.frameCount;
                    s_playing = Application.isPlaying ? 1 : 0;
                }
                catch (Exception) { /* during domain unload the bindings may be gone */ }
                frame = s_frame.ToString();
                playing = s_playing.ToString();
            }
            else
            {
                frame = "~" + s_frame;
                playing = "~" + s_playing;
            }

            var sb = new StringBuilder(160);
            lock (Gate)
            {
                if (s_inWrite > 0) return; // re-entrancy from a log hook
                s_inWrite++;
                try
                {
                    if (s_seq < 0)
                    {
                        if (File.Exists(path))
                        {
                            long n = 0;
                            foreach (var _ in File.ReadLines(path)) n++;
                            s_seq = Math.Max(0, n - 1);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(path));
                            File.WriteAllText(path, Header + "\n");
                            s_seq = 0;
                        }
                    }
                    s_seq++;
                    sb.Append(s_seq).Append('\t')
                      .Append(Ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                      .Append(frame).Append('\t')
                      .Append(tid).Append('\t')
                      .Append(main ? '1' : '0').Append('\t')
                      .Append(playing).Append('\t')
                      .Append(Domain).Append('\t')
                      .Append(Clean(Session)).Append('\t')
                      .Append(Clean(group)).Append('\t')
                      .Append(Clean(cell)).Append('\t')
                      .Append(Clean(evt)).Append('\t')
                      .Append(Clean(detail)).Append('\n');
                    File.AppendAllText(path, sb.ToString());
                }
                catch (Exception)
                {
                    // never let the logger change the behaviour under test
                }
                finally
                {
                    s_inWrite--;
                }
            }
        }

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace('\t', ' ').Replace('\r', ' ');
            int nl = s.IndexOf('\n');
            if (nl >= 0) s = s.Substring(0, nl);
            return s.Length > 300 ? s.Substring(0, 300) : s;
        }

        public static string Describe(Exception e)
        {
            if (e == null) return "null";
            string msg = e.Message ?? "";
            return e.GetType().FullName + ": " + Clean(msg);
        }

        public static string FirstLine(string s) => Clean(s);
    }

    /// <summary>Kept alive by an async state machine; logs when the state machine has been collected.</summary>
    public sealed class Sentinel
    {
        readonly string _group, _cell;
        public Sentinel(string group, string cell) { _group = group; _cell = cell; }

        ~Sentinel()
        {
            string unloading = "?";
            try { unloading = AppDomain.CurrentDomain.IsFinalizingForUnload().ToString(); } catch (Exception) { }
            L.W(_group, _cell, "collected", "shutdown=" + Environment.HasShutdownStarted + " domainUnload=" + unloading);
        }
    }
}
