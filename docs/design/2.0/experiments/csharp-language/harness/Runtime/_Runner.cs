// Runs every registered probe and appends one line per probe to a file as it goes, so a crash keeps earlier results.
using System;
using System.IO;
using System.Reflection;

namespace LangProbe
{
    public static class FeatureRunner
    {
        public static void RunAll(string label, string outPath)
        {
            File.WriteAllText(outPath, "#\tlabel\t" + label + "\n" + LangProbeEnv.Describe());
            int ok = 0, fail = 0;
            for (int i = 0; i < Registry.Ids.Length; i++)
            {
                string r;
                try { r = Registry.Run(i); }
                catch (Exception e)
                {
                    if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                    r = "EXCEPTION " + e.GetType().FullName + ": " + OneLine(e.Message);
                }
                if (r == "ok") ok++; else fail++;
                File.AppendAllText(outPath, Registry.Ids[i] + "\t" + OneLine(r) + "\n");
            }
            foreach (var gate in new[] { "LangProbe.Gates.U7DefineConstraint, LangProbe.GateU7",
                                         "LangProbe.Gates.U7VersionDefine, LangProbe.GateVersionDefine",
                                         "LangProbe.Gates.U7IfBlock, LangProbe.GateIf" })
            {
                var t = Type.GetType(gate);
                string r = t == null ? "absent" : (string)t.GetMethod("Run").Invoke(null, null);
                File.AppendAllText(outPath, "gate:" + gate.Split(',')[1].Trim() + "\t" + r + "\n");
            }
            File.AppendAllText(outPath, "#\tsummary\tok=" + ok + " notok=" + fail + "\n#\tdone\n");
        }

        static string OneLine(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
    }
}
