// -executeMethod PositioningBench.BurstCheckRunner.Run -burstOut <file>
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Burst;
using UnityEditor;
using UnityEngine;

namespace PositioningBench
{
    public static class BurstCheckRunner
    {
        private static readonly List<string> Logs = new List<string>();

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-burstOut");
            string outPath = i >= 0 ? args[i + 1] : "burst-check.md";

            Application.logMessageReceived += (condition, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception) Logs.Add(condition);
            };

            var sb = new StringBuilder();
            sb.AppendLine("## Burst check, Unity " + Application.unityVersion);
            sb.AppendLine();
            sb.AppendLine("- Burst enabled: " + BurstCompiler.IsEnabled + "; synchronous compilation of function pointers in the Editor");
            sb.AppendLine();
            sb.AppendLine("| Candidate | Burst | Detail |");
            sb.AppendLine("|---|---|---|");
            Check(sb, "1. `Result<int, GameError>` constructed, branched on and read (`Value`, `Error`)", BurstCandidates.StructOnly, 41, 41);
            Check(sb, "2. `TryGetValue(out value)`", BurstCandidates.TryGetValue, 41, 41);
            Check(sb, "3. Prototype `MapF<..., TFunc>(TFunc)` with a struct functor", BurstCandidates.StructFunctorMap, 41, 42);
            Check(sb, "4. NOPE's `Map(Func<T, TNew>)` with a non-capturing lambda", DelegateCandidate.DelegateMap, 41, 42);
            Check(sb, "5. `Deconstruct` of `Result` (#90): `var (isSuccess, value, error) = r` and `r is (true, var v, _)`", BurstCandidates.DeconstructResult, 41, 41);
            Check(sb, "6. `Deconstruct` of `Maybe` (#90): `m is (true, var v)` on `Maybe<int>.From(x)`", BurstCandidates.DeconstructMaybe, 41, 41);
            Check(sb, "7. `GetValueOrDefault(defaultValue)` and `GetValueOrDefault()` (#91), on a success and on a failure", BurstCandidates.ValueOrDefault, 41, 41);
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log(sb.ToString());
            EditorApplication.Exit(0);
        }

        private static void Check(StringBuilder sb, string name, BurstCandidates.IntFunc method, int input, int expected)
        {
            Logs.Clear();
            string verdict, detail;
            try
            {
                FunctionPointer<BurstCandidates.IntFunc> fp = BurstCompiler.CompileFunctionPointer(method);
                int actual = fp.Invoke(input);
                if (actual >= 1000)
                {
                    verdict = "not compiled";
                    detail = "ran as managed code (returned " + (actual - 1000) + " for " + input + ")";
                }
                else
                {
                    verdict = actual == expected ? "compiled" : "WRONG RESULT";
                    detail = "Burst code returned " + actual + " for " + input;
                }
            }
            catch (Exception e)
            {
                verdict = "rejected";
                detail = FirstLine(e.Message);
            }
            foreach (string log in Logs)
            {
                if (log.Contains("Burst error") || log.Contains("BC1")) { verdict = "rejected"; detail = FirstLine(log); break; }
            }
            sb.AppendLine("| " + name + " | " + verdict + " | " + detail.Replace("|", "\\|") + " |");
        }

        private static string FirstLine(string s)
        {
            s = s.Trim();
            int n = s.IndexOf('\n');
            s = n > 0 ? s.Substring(0, n) : s;
            return s.Length > 300 ? s.Substring(0, 300) + "..." : s;
        }
    }
}
