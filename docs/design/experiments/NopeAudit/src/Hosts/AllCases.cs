using System;
using System.Collections.Generic;

namespace NopeAudit
{
    // AUDIT_NO_CURRENT / AUDIT_NO_NEXT / AUDIT_NO_NEXTINL leave a variant out. The code-size measurement uses them
    // to build one player per variant (unity/code-size.sh); every other host registers all three.
    public static class AllCases
    {
        public static List<BenchCase> Create()
        {
            var list = new List<BenchCase>();
#if !AUDIT_NO_CURRENT
            NopeAudit.Current.Scenarios.Register(list);
#endif
#if !AUDIT_NO_NEXT
            NopeAudit.Next.Scenarios.Register(list);
#endif
#if !AUDIT_NO_NEXTINL
            NopeAudit.NextInl.Scenarios.Register(list);
#endif
            // group by scenario (stable), keep variant order current -> next -> next+inline
            var order = new Dictionary<string, int>();
            foreach (var c in list) if (!order.ContainsKey(c.Scenario)) order[c.Scenario] = order.Count;
            var indexed = new List<KeyValuePair<int, BenchCase>>();
            for (int i = 0; i < list.Count; i++) indexed.Add(new KeyValuePair<int, BenchCase>(order[list[i].Scenario] * 1000 + i, list[i]));
            indexed.Sort((a, b) => a.Key.CompareTo(b.Key));
            var sorted = new List<BenchCase>();
            foreach (var kv in indexed) sorted.Add(kv.Value);
            return sorted;
        }

        public static void ReportSizes(Action<string, string, int> report)
        {
#if !AUDIT_NO_CURRENT
            NopeAudit.Current.Scenarios.ReportSizes(report);
#endif
#if !AUDIT_NO_NEXT
            NopeAudit.Next.Scenarios.ReportSizes(report);
#endif
        }
    }
}
