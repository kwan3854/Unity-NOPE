// Rows that need UnityEngine.Object, so players only (#85): what Maybe<T>.FromAlive and the other liveness
// helpers cost next to Maybe<T>.From, on live and on destroyed GameObjects.
//
// Unlike BenchList, a row calls its operation directly in its loop, with no delegate per operation: the
// operations here take a few nanoseconds, and a shared constant would understate the ratio that #85 bounds
// (FromAlive at most twice From). The objects come from an array, one after the other, so that no compiler can
// hoist the check out of the loop. The checksum is the number of operations that produced a value.
#if BENCH_NOPE
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.UnityKit;
using UnityEngine;

namespace PositioningBench
{
    public static class UnityObjectBenches
    {
        private const int Count = 64;
        private const int Mask = Count - 1;

        private static GameObject[] _live, _destroyed;
        private static Maybe<GameObject>[] _liveMaybes, _destroyedMaybes;
        private static SerializableMaybe<GameObject>[] _liveFields, _destroyedFields;

        /// <summary>Adds the rows. Call on the main thread: it creates and destroys GameObjects.</summary>
        public static void Add(List<Bench> list)
        {
            if (_live == null) Setup();

            const string g = "7. Unity objects: Maybe<T>.FromAlive against Maybe<T>.From (#85, players only)";

            const string live = "live GameObject";
            list.Add(new Bench(g, live, "hand-written: (object)go != null (reference check)", n => ReferenceCheck(_live, n)));
            list.Add(new Bench(g, live, "hand-written: go != null (Unity's operator)", n => UnityCheck(_live, n)));
            list.Add(new Bench(g, live, "hand-written: go != null ? Maybe<GameObject>.From(go) : None (the floor of a liveness check)", n => UnityCheckThenFrom(_live, n)));
            list.Add(new Bench(g, live, "NOPE Maybe<GameObject>.From (no liveness check)", n => From(_live, n)));
            list.Add(new Bench(g, live, "NOPE Maybe<GameObject>.FromAlive", n => FromAlive(_live, n)));
            list.Add(new Bench(g, live, "NOPE SerializableMaybe<GameObject>.ToMaybe()", n => ToMaybe(_liveFields, n)));
            list.Add(new Bench(g, live, "NOPE Maybe<GameObject>.WhereAlive()", n => WhereAlive(_liveMaybes, n)));
            list.Add(new Bench(g, live, "NOPE Maybe<GameObject>.TryGetAlive", n => TryGetAlive(_liveMaybes, n)));

            const string destroyed = "destroyed GameObject (DestroyImmediate)";
            list.Add(new Bench(g, destroyed, "hand-written: go != null (Unity's operator)", n => UnityCheck(_destroyed, n)));
            list.Add(new Bench(g, destroyed, "hand-written: go != null ? Maybe<GameObject>.From(go) : None (the floor of a liveness check)", n => UnityCheckThenFrom(_destroyed, n)));
            list.Add(new Bench(g, destroyed, "NOPE Maybe<GameObject>.FromAlive", n => FromAlive(_destroyed, n)));
            list.Add(new Bench(g, destroyed, "NOPE SerializableMaybe<GameObject>.ToMaybe()", n => ToMaybe(_destroyedFields, n)));
            list.Add(new Bench(g, destroyed, "NOPE Maybe<GameObject>.WhereAlive()", n => WhereAlive(_destroyedMaybes, n)));
            list.Add(new Bench(g, destroyed, "NOPE Maybe<GameObject>.TryGetAlive", n => TryGetAlive(_destroyedMaybes, n)));

            // Maybe<T>.From does not see that the object was destroyed: every operation has a value, so its checksum
            // differs from the rows above and it is a scenario of its own.
            const string noCheck = "destroyed GameObject, no liveness check";
            list.Add(new Bench(g, noCheck, "hand-written: (object)go != null (reference check)", n => ReferenceCheck(_destroyed, n)));
            list.Add(new Bench(g, noCheck, "NOPE Maybe<GameObject>.From", n => From(_destroyed, n)));
        }

        private static void Setup()
        {
            _live = new GameObject[Count];
            _destroyed = new GameObject[Count];
            _liveMaybes = new Maybe<GameObject>[Count];
            _destroyedMaybes = new Maybe<GameObject>[Count];
            _liveFields = new SerializableMaybe<GameObject>[Count];
            _destroyedFields = new SerializableMaybe<GameObject>[Count];
            for (int i = 0; i < Count; i++)
            {
                _live[i] = new GameObject("live " + i);
                Object.DontDestroyOnLoad(_live[i]);
                _destroyed[i] = new GameObject("destroyed " + i);
                Object.DestroyImmediate(_destroyed[i]);

                // Maybe<T>.From and the SerializableMaybe constructor check only for a null reference, so the
                // destroyed objects are held with a value, as they would be after Destroy.
                _liveMaybes[i] = Maybe<GameObject>.From(_live[i]);
                _destroyedMaybes[i] = Maybe<GameObject>.From(_destroyed[i]);
                _liveFields[i] = new SerializableMaybe<GameObject>(_live[i]);
                _destroyedFields[i] = new SerializableMaybe<GameObject>(_destroyed[i]);
            }
        }

        private static long ReferenceCheck(GameObject[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if ((object)a[k] != null) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long UnityCheck(GameObject[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[k] != null) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        // What any conversion that checks liveness must do at least: Unity's operator, then a Maybe with the value.
        private static long UnityCheckThenFrom(GameObject[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                GameObject go = a[k];
                if ((go != null ? Maybe<GameObject>.From(go) : Maybe<GameObject>.None).HasValue) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long From(GameObject[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (Maybe<GameObject>.From(a[k]).HasValue) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long FromAlive(GameObject[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (Maybe<GameObject>.FromAlive(a[k]).HasValue) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long ToMaybe(SerializableMaybe<GameObject>[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[k].ToMaybe().HasValue) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long WhereAlive(Maybe<GameObject>[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[k].WhereAlive().HasValue) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }

        private static long TryGetAlive(Maybe<GameObject>[] a, int n)
        {
            long s = 0;
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[k].TryGetAlive(out _)) s++;
                k = (k + 1) & Mask;
            }
            return s;
        }
    }
}
#endif
