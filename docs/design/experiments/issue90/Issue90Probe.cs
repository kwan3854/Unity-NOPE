// #90: what Debug.Log prints for Result, Maybe and Unit in a player built with managed stripping, and what the
// message of Value and Deconstruct give there. run-probe.sh copies this file into the "nope" project of
// docs/design/experiments/positioning/unity (which defines BENCH_NOPE) for the probe builds only; it is never part
// of a size build. Started with -issue90Out <file>, it writes one line per case and quits; without it, it does nothing.
#if BENCH_NOPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PositioningBench
{
    public static class Issue90Probe
    {
        private enum Code
        {
            None = 0,
            NotFound = 7,
        }

        private static readonly List<string> Logged = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-issue90Out");
            if (at < 0 || at + 1 >= args.Length) return;

            var report = new StringBuilder();
#if ENABLE_IL2CPP
            report.Append("backend IL2CPP");
#elif ENABLE_CORECLR
            report.Append("backend CoreCLR");
#else
            report.Append("backend Mono");
#endif
            report.Append(", Unity ").Append(Application.unityVersion).Append('\n');

            Application.logMessageReceived += OnLog;
            try
            {
                // What Debug.Log(object) prints: the condition of the log message, as the player log shows it.
                Case(report, "Result<int, string>.Success(42)", Result<int, string>.Success(42), "Success(42)");
                Case(report, "Result<int, string>.Failure(\"not enough gold\")", Result<int, string>.Failure("not enough gold"), "Failure(not enough gold)");
                Case(report, "default(Result<int, string>)", default(Result<int, string>), "Failure(null)");
                Case(report, "default(Result<string, int>)", default(Result<string, int>), "Failure(0)");
                Case(report, "Result<string, string>.Success(null)", Result<string, string>.Success(null), "Success(null)");
                Case(report, "Result<int, Code>.Failure(Code.NotFound)", Result<int, Code>.Failure(Code.NotFound), "Failure(NotFound)");
                Case(report, "Result<Result<int, string>, string>.Success(Failure(\"x\"))", Result<Result<int, string>, string>.Success(Result<int, string>.Failure("x")), "Success(Failure(x))");
                Case(report, "Result<Unit, string>.Success(Unit.Value)", Result<Unit, string>.Success(Unit.Value), "Success(())");
                Case(report, "Maybe<int>.From(42)", Maybe<int>.From(42), "Some(42)");
                Case(report, "Maybe<int>.None", Maybe<int>.None, "None");
                Case(report, "Maybe<string>.From(\"x\")", Maybe<string>.From("x"), "Some(x)");
                Case(report, "Maybe<Maybe<int>>.From(Maybe<int>.None)", Maybe<Maybe<int>>.From(Maybe<int>.None), "Some(None)");
                Case(report, "Unit.Value", Unit.Value, "()");

                var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                var before = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = comma;
                try
                {
                    Case(report, "Result<double, string>.Success(1.5), current culture with a comma (1.5 prints as " + 1.5 + ")", Result<double, string>.Success(1.5), "Success(1.5)");
                }
                finally
                {
                    CultureInfo.CurrentCulture = before;
                }

                string message;
                try
                {
                    var unused = Result<int, Code>.Failure(Code.NotFound).Value;
                    message = "no exception: " + unused;
                }
                catch (InvalidOperationException e)
                {
                    message = e.Message;
                }
                Line(report, "Result<int, Code>.Failure(Code.NotFound).Value throws", message, "Attempted to access Value of a failed Result. Error: NotFound");

                var (isSuccess, value, error) = Result<int, string>.Failure("x");
                Line(report, "var (isSuccess, value, error) = Failure(\"x\")", isSuccess + ", " + value + ", " + error, "False, 0, x");
                Line(report, "switch (true, var v, _) / (false, _, var e) on Success(3)", Pick(Result<int, string>.Success(3)), "value 3");
                Line(report, "Maybe<int>.From(4) is (true, var v)", Maybe<int>.From(4) is (true, var four) ? "value " + four : "no match", "value 4");
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
            }

            File.WriteAllText(args[at + 1], report.ToString());
            Application.Quit(0);
        }

        private static string Pick(Result<int, string> result) => result switch
        {
            (true, var v, _) => "value " + v,
            (false, _, var e) => "error " + e,
        };

        private static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Log) Logged.Add(condition);
        }

        private static void Case(StringBuilder report, string expression, object value, string expected)
        {
            int before = Logged.Count;
            Debug.Log(value);
            string printed = Logged.Count == before + 1 ? Logged[before] : "(" + (Logged.Count - before) + " log messages)";
            Line(report, "Debug.Log(" + expression + ")", printed, expected);
        }

        private static void Line(StringBuilder report, string what, string actual, string expected)
        {
            report.Append(actual == expected ? "ok   " : "FAIL ").Append(what).Append(" => ").Append(actual);
            if (actual != expected) report.Append("   (expected ").Append(expected).Append(')');
            report.Append('\n');
        }
    }
}
#endif
