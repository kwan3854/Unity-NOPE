// Rough per-call cost of the checks (ns/op). Every case walks a 1024-entry array (64 distinct objects repeated) so the
// check cannot be hoisted out of the loop; the "ref null check" case measures the loop and array load themselves.
// One sample = `ops` calls timed with Stopwatch, one sample per frame; the first pass warms each case up in rounds
// separated by 150 ms pauses (CoreCLR tiers code up from a background thread). min and median over all samples.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FakeNull
{
    public static class Bench
    {
        private const int Mask = 1023;
        public static long Checksum;

        private sealed class Case
        {
            public string Name, Detail;
            public Func<int, long> Run;
            public readonly List<double> Ns = new List<double>();
        }

        public static IEnumerator Run(StringBuilder sb, string label, int passes, int samples, int ops)
        {
            var live = new GameObject[64];
            var dead = new GameObject[64];
            var livePb = new ProbeBehaviour[64];
            var deadPb = new ProbeBehaviour[64];
            for (int i = 0; i < 64; i++)
            {
                live[i] = new GameObject("BenchLive" + i);
                livePb[i] = live[i].AddComponent<ProbeBehaviour>();
                dead[i] = new GameObject("BenchDead" + i);
                deadPb[i] = dead[i].AddComponent<ProbeBehaviour>();
                Object.DestroyImmediate(dead[i]);
            }
            var liveGos = Fill(i => live[i]);
            var deadGos = Fill(i => dead[i]);
            var plain = new PlainClass[64]; for (int i = 0; i < 64; i++) plain[i] = new PlainClass();
            var plains = Fill(i => plain[i]);
            var strs = Fill(i => "s" + i);
            var ints = Fill(i => i);
            var structs = Fill(i => new PlainStruct { A = i });
            var pp = new PlainProbe[64]; for (int i = 0; i < 64; i++) pp[i] = new PlainProbe();
            var iPlain = Fill<IProbe>(i => pp[i]);
            var iLivePb = Fill<IProbe>(i => livePb[i]);
            var oLiveGo = Fill<object>(i => live[i]);
            var iDeadPb = Fill<IProbe>(i => deadPb[i]);
            var te = new TrueEquals[64]; for (int i = 0; i < 64; i++) te[i] = new TrueEquals();
            var trues = Fill(i => te[i]);
            var th = new ThrowingEquals[64]; for (int i = 0; i < 64; i++) th[i] = new ThrowingEquals();
            var throwers = Fill(i => th[i]);

            var cases = new List<Case>
            {
                C("ref null check", "(object)x == null, generic T=GameObject, live", n => RunRef(liveGos, n)),
                C("unity == live", "x == null, static type GameObject, live", n => RunUnityEq(liveGos, n)),
                C("unity == destroyed", "x == null, static type GameObject, destroyed", n => RunUnityEq(deadGos, n)),
                C("unity bool live", "if (x), GameObject, live", n => RunImplicit(liveGos, n)),
                C("unity bool destroyed", "if (x), GameObject, destroyed", n => RunImplicit(deadGos, n)),
                C("L1 GameObject live", "x is null || x.Equals(null), T=GameObject, live", n => RunL1(liveGos, n)),
                C("L1 GameObject destroyed", "x is null || x.Equals(null), T=GameObject, destroyed", n => RunL1(deadGos, n)),
                C("L2 GameObject live", "per-T flag then x.Equals(null), T=GameObject, live", n => RunL2(liveGos, n)),
                C("L2 GameObject destroyed", "per-T flag then x.Equals(null), T=GameObject, destroyed", n => RunL2(deadGos, n)),
                C("L3 GameObject live", "per-T flag + runtime type then x.Equals(null), T=GameObject, live", n => RunL3(liveGos, n)),
                C("L1 object->GameObject live", "x is null || x.Equals(null), T=object holding live GameObject", n => RunL1(oLiveGo, n)),
                C("L3 object->GameObject live", "L3, T=object holding live GameObject", n => RunL3(oLiveGo, n)),
                C("ref null check PlainClass", "(object)x == null, T=PlainClass", n => RunRef(plains, n)),
                C("L1 PlainClass", "x is null || x.Equals(null), T=PlainClass", n => RunL1(plains, n)),
                C("L2 PlainClass", "per-T flag, T=PlainClass (flag false: no Equals call)", n => RunL2(plains, n)),
                C("L1 string", "x is null || x.Equals(null), T=string", n => RunL1(strs, n)),
                C("L2 string", "per-T flag, T=string", n => RunL2(strs, n)),
                C("L1 int", "x is null || x.Equals(null), T=int", n => RunL1(ints, n)),
                C("L2 int", "per-T flag, T=int", n => RunL2(ints, n)),
                C("L1 PlainStruct", "x is null || x.Equals(null), T=PlainStruct (ValueType.Equals, boxes)", n => RunL1(structs, n)),
                C("L2 PlainStruct", "per-T flag, T=PlainStruct", n => RunL2(structs, n)),
                C("L1 IProbe->PlainProbe", "x is null || x.Equals(null), T=IProbe holding a plain class", n => RunL1(iPlain, n)),
                C("L2 IProbe->PlainProbe", "per-T flag (true for interfaces), T=IProbe holding a plain class", n => RunL2(iPlain, n)),
                C("L3 IProbe->PlainProbe", "per-T flag + runtime type, T=IProbe holding a plain class", n => RunL3(iPlain, n)),
                C("L1 IProbe->live MonoBehaviour", "x is null || x.Equals(null), T=IProbe holding a live MonoBehaviour", n => RunL1(iLivePb, n)),
                C("L2 IProbe->live MonoBehaviour", "per-T flag (true for interfaces), T=IProbe holding a live MonoBehaviour", n => RunL2(iLivePb, n)),
                C("L3 IProbe->live MonoBehaviour", "per-T flag + runtime type, T=IProbe holding a live MonoBehaviour", n => RunL3(iLivePb, n)),
                C("L2 IProbe->destroyed MonoBehaviour", "per-T flag, T=IProbe holding a destroyed MonoBehaviour", n => RunL2(iDeadPb, n)),
                C("L1 TrueEquals", "x is null || x.Equals(null), T=TrueEquals (Equals returns true: L1 answers 'none', wrongly)", n => RunL1(trues, n)),
                C("L2 TrueEquals", "per-T flag, T=TrueEquals (flag false: no Equals call)", n => RunL2(trues, n)),
                C("L2 ThrowingEquals", "per-T flag, T=ThrowingEquals (flag false; L1 throws on every call and is not timed)", n => RunL2(throwers, n)),
            };

            var sw = new Stopwatch();
            for (int pass = 0; pass < passes; pass++)
            {
                foreach (Case c in cases)
                {
                    int rounds = pass == 0 ? 4 : 1;
                    for (int round = 0; round < rounds; round++)
                    {
                        for (int k = 0; k < 4; k++) Checksum += c.Run(ops / 4);
                        if (pass == 0) yield return new WaitForSecondsRealtime(0.15f);
                        else yield return null;
                    }
                    for (int s = 0; s < samples; s++)
                    {
                        sw.Restart();
                        long hits = c.Run(ops);
                        sw.Stop();
                        Checksum += hits;
                        c.Ns.Add(sw.ElapsedTicks * (1e9 / Stopwatch.Frequency) / ops);
                        yield return null;
                    }
                }
            }

            sb.Append("# columns: target\tcase\tdetail\tmin_ns\tmedian_ns\tsamples\tops_per_sample\n");
            foreach (Case c in cases)
            {
                c.Ns.Sort();
                sb.Append(label).Append('\t').Append(c.Name).Append('\t').Append(c.Detail).Append('\t')
                  .Append(c.Ns[0].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append(c.Ns[c.Ns.Count / 2].ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append(c.Ns.Count).Append('\t').Append(ops).Append('\n');
            }
            sb.Append("# checksum ").Append(Checksum).Append('\n');

            for (int i = 0; i < 64; i++) Object.DestroyImmediate(live[i]);
        }

        private static Case C(string name, string detail, Func<int, long> run) => new Case { Name = name, Detail = detail, Run = run };

        private static T[] Fill<T>(Func<int, T> make)
        {
            var a = new T[1024];
            for (int i = 0; i < a.Length; i++) a[i] = make(i & 63);
            return a;
        }

        private static long RunRef<T>(T[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if ((object)a[i & Mask] == null) h++;
            return h;
        }

        private static long RunUnityEq(GameObject[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if (a[i & Mask] == null) h++;
            return h;
        }

        private static long RunImplicit(GameObject[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if (a[i & Mask]) h++;
            return h;
        }

        private static long RunL1<T>(T[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if (Lib.IsNoneL1(a[i & Mask])) h++;
            return h;
        }

        private static long RunL2<T>(T[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if (Lib.IsNoneL2(a[i & Mask])) h++;
            return h;
        }

        private static long RunL3<T>(T[] a, int n)
        {
            long h = 0;
            for (int i = 0; i < n; i++) if (Lib.IsNoneL3(a[i & Mask])) h++;
            return h;
        }
    }
}
