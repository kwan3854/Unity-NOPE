// The same pipeline (see RowsOwn.cs) with no library: `bool TryX(out)` and exceptions, plus the positive and
// negative controls of the allocation probe, plus the Maybe rows.
#pragma warning disable CS1998
using System;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using NOPE;
using UnityEngine;

namespace ProtoBench
{
    public static class PlainSync
    {
        // ---- bool TryX(out value, out error) ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryParse(int x, out int value, out Code error)
        {
            if (x == int.MinValue) { value = 0; error = Code.NotNumber; return false; }
            value = x + 1; error = Code.None; return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryValidate(int v, out int value, out Code error)
        {
            if (v < 0) { value = 0; error = Code.OutOfRange; return false; }
            value = v + 1; error = Code.None; return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryCompute(int v, out int value, out Code error)
        {
            value = v + 1; error = Code.None; return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool TryPipeline(int x, out int value, out Code error)
        {
            value = 0;
            if (!TryParse(x, out int a, out error)) return false;
            if (!TryValidate(a, out int b, out error)) return false;
            return TryCompute(b, out value, out error);
        }

        public static long RunTry(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
                s += TryPipeline(Marks.In(i, fail), out int v, out Code e) ? v : Marks.Fail + (int)e;
            return s;
        }

        // ---- exceptions ----
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int ParseX(int x)
        {
            if (x == int.MinValue) throw new FormatException("not a number");
            return x + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int ValidateX(int v)
        {
            if (v < 0) throw new ArgumentOutOfRangeException(nameof(v));
            return v + 1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int ComputeX(int v) => v + 1;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int PipelineX(int x) => ComputeX(ValidateX(ParseX(x)));

        public static long RunThrow(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    s += PipelineX(Marks.In(i, fail));
                }
                catch (ArgumentOutOfRangeException)
                {
                    s += Marks.Fail + 2;
                }
            }
            return s;
        }
    }

    public static class PlainUniTask
    {
        public static async UniTask<int> Parse(int x)
        {
            if (x == int.MinValue) throw new FormatException("not a number");
            return x + 1;
        }

        public static async UniTask<int> Validate(int v)
        {
            if (v < 0) throw new ArgumentOutOfRangeException(nameof(v));
            return v + 1;
        }

        public static async UniTask<int> Compute(int v) => v + 1;

        public static async UniTask<int> Pipeline(int x)
        {
            int a = await Parse(x);
            int b = await Validate(a);
            return await Compute(b);
        }

        public static long Run(int n, bool fail)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                try
                {
                    s += Pipeline(Marks.In(i, fail)).GetAwaiter().GetResult();
                }
                catch (ArgumentOutOfRangeException)
                {
                    s += Marks.Fail + 2;
                }
            }
            return s;
        }
    }

    /// <summary>Controls of the allocation probe: a loop that allocates nothing, and two that allocate a known amount.</summary>
    public static class Controls
    {
        private static object _sink;
        private static long[] _sinkArray;

        public static long RunEmpty(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) s += Step(i);
            return s;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Step(int i) => i & 1023;

        public static long RunNewObject(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                _sink = new object();
                s += Step(i);
            }
            return s;
        }

        public static long RunNewLongArray4(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++)
            {
                _sinkArray = new long[4];
                s += Step(i);
            }
            return s;
        }
    }

    public interface IProbe
    {
        int Number { get; }
    }

    public sealed class ProbeBehaviour : MonoBehaviour, IProbe
    {
        public int number = 1;
        public int Number => number;
    }

    /// <summary>
    /// What a use-time liveness check costs. Every row reads 16 pre-built optionals in turn and adds 1 per value
    /// that is present; all objects are alive, so every row returns the same checksum.
    /// </summary>
    public static class MaybeRows
    {
        private const int N = 16;
        private static GameObject[] _objects;
        private static ProbeBehaviour[] _behaviours;
        private static readonly Maybe<int>[] Ints = new Maybe<int>[N];
        private static readonly Maybe<string>[] Strings = new Maybe<string>[N];
        private static readonly Maybe<GameObject>[] GameObjects = new Maybe<GameObject>[N];
        private static readonly Maybe<IProbe>[] Probes = new Maybe<IProbe>[N];
        private static readonly IProbe[] RawProbes = new IProbe[N];
        private static readonly CSharpFunctionalExtensions.Maybe<GameObject>[] CfeGameObjects = new CSharpFunctionalExtensions.Maybe<GameObject>[N];
        private static readonly CSharpFunctionalExtensions.Maybe<int>[] CfeInts = new CSharpFunctionalExtensions.Maybe<int>[N];

        public static void Setup()
        {
            if (_objects != null) return;
            _objects = new GameObject[N];
            _behaviours = new ProbeBehaviour[N];
            for (int i = 0; i < N; i++)
            {
                _objects[i] = new GameObject("maybe-row-" + i);
                UnityEngine.Object.DontDestroyOnLoad(_objects[i]);
                _behaviours[i] = _objects[i].AddComponent<ProbeBehaviour>();
                Ints[i] = Maybe.From(i);
                Strings[i] = Maybe.From("s" + i);
                GameObjects[i] = Maybe.From(_objects[i]);
                Probes[i] = Maybe.From<IProbe>(_behaviours[i]);
                RawProbes[i] = _behaviours[i];
                CfeGameObjects[i] = CSharpFunctionalExtensions.Maybe<GameObject>.From(_objects[i]);
                CfeInts[i] = CSharpFunctionalExtensions.Maybe<int>.From(i);
            }
        }

        public static long RunOwnInt(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (Ints[i & 15].TryGetValue(out _)) s++;
            return s;
        }

        public static long RunCfeInt(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (CfeInts[i & 15].HasValue) s++;
            return s;
        }

        public static long RunOwnString(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (Strings[i & 15].TryGetValue(out _)) s++;
            return s;
        }

        public static long RunOwnGameObject(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (GameObjects[i & 15].TryGetValue(out _)) s++;
            return s;
        }

        public static long RunOwnInterface(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (Probes[i & 15].TryGetValue(out _)) s++;
            return s;
        }

        /// <summary>CFE's HasValue: a bool read. It does not look at the object, so it cannot see a destroyed one.</summary>
        public static long RunCfeGameObject(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (CfeGameObjects[i & 15].HasValue) s++;
            return s;
        }

        /// <summary>CFE's Maybe with the Companion helper that adds the check at the call site.</summary>
        public static long RunCfeGameObjectAlive(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (NopeCompanion.UnityMaybe.TryGetAlive(CfeGameObjects[i & 15], out _)) s++;
            return s;
        }

        /// <summary>What Unity code writes today: <c>if (go != null)</c>, Unity's overloaded operator.</summary>
        public static long RunRawUnityNotEquals(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (_objects[i & 15] != null) s++;
            return s;
        }

        /// <summary>A plain C# reference check, which a destroyed object passes.</summary>
        public static long RunRawReferenceNotNull(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if ((object)_objects[i & 15] != null) s++;
            return s;
        }

        /// <summary>The engine-free check (virtual Equals(null) behind a per-T flag), for an engine-free core assembly.</summary>
        public static long RunEngineFreeGameObject(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (!UnityNullEngineFree.IsDead(_objects[i & 15])) s++;
            return s;
        }

        public static long RunEngineFreeInterface(int n)
        {
            long s = 0;
            for (int i = 0; i < n; i++) if (!UnityNullEngineFree.IsDead(RawProbes[i & 15])) s++;
            return s;
        }
    }
}
