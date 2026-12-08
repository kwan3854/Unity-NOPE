// Every measured row. "n" is 3 (pipeline steps) for pipeline rows and 0 for the others.
using System.Collections.Generic;

namespace ProtoBench
{
    public static class BenchList
    {
        public static List<Bench> Create()
        {
            var l = new List<Bench>();

            // ---- controls of the allocation probe ----
            l.Add(new Bench("K0", "control", 0, "empty loop (negative control: 0 B)", "control", Controls.RunEmpty));
            l.Add(new Bench("K1", "control", 0, "new object() per operation (positive control)", "control", Controls.RunNewObject));
            l.Add(new Bench("K2", "control", 0, "new long[4] per operation (positive control)", "control", Controls.RunNewLongArray4));

            // ---- synchronous pipeline, success ----
            l.Add(new Bench("P1", "sync", 3, "no library: bool TryX(out value, out enum)", "sync ok", n => PlainSync.RunTry(n, false)));
            l.Add(new Bench("P2", "sync", 3, "no library: exceptions, nothing thrown", "sync ok", n => PlainSync.RunThrow(n, false)));
            l.Add(new Bench("G1", "sync", 3, "Guard: own Result<int, Error>, TryGetValue guards", "sync ok", n => OwnSync.RunGuard(n, false)));
            l.Add(new Bench("G2", "sync", 3, "Guard: own Result<int, enum>, TryGetValue guards", "sync ok", n => OwnSync.RunGuardC(n, false)));
            l.Add(new Bench("G3", "sync", 3, "own Result<int, Error>, fluent Bind with static lambdas", "sync ok", n => OwnSync.RunFluent(n, false)));
            l.Add(new Bench("C1", "sync", 3, "Companion: CFE Result<int, NOPE.Error>, TryGetValue guards", "sync ok", n => CfeSync.RunGuard(n, false)));
            l.Add(new Bench("C2", "sync", 3, "CFE Result<int, enum>, TryGetValue guards", "sync ok", n => CfeSync.RunGuardC(n, false)));
            l.Add(new Bench("C3", "sync", 3, "CFE README style: Result<int> (string error), fluent Bind", "sync ok", n => CfeSync.RunFluentString(n, false)));

            // ---- synchronous pipeline, failure at step 2 ----
            l.Add(new Bench("P1f", "sync-fail", 3, "no library: bool TryX(out value, out enum)", "sync fail", n => PlainSync.RunTry(n, true)));
            l.Add(new Bench("P2f", "sync-fail", 3, "no library: throw, caught by the caller of the pipeline", "sync fail", n => PlainSync.RunThrow(n, true)));
            l.Add(new Bench("G1f", "sync-fail", 3, "Guard: own Result<int, Error>, Error.New at the failing step", "sync fail", n => OwnSync.RunGuard(n, true)));
            l.Add(new Bench("G2f", "sync-fail", 3, "Guard: own Result<int, enum>", "sync fail", n => OwnSync.RunGuardC(n, true)));
            l.Add(new Bench("G3f", "sync-fail", 3, "own Result<int, Error>, fluent Bind with static lambdas", "sync fail", n => OwnSync.RunFluent(n, true)));
            l.Add(new Bench("C1f", "sync-fail", 3, "Companion: CFE Result<int, NOPE.Error>", "sync fail", n => CfeSync.RunGuard(n, true)));
            l.Add(new Bench("C2f", "sync-fail", 3, "CFE Result<int, enum>", "sync fail", n => CfeSync.RunGuardC(n, true)));
            l.Add(new Bench("C3f", "sync-fail", 3, "CFE README style: Result<int> (string error), fluent Bind", "sync fail", n => CfeSync.RunFluentString(n, true)));

            // ---- async pipeline, every step completes synchronously ----
            l.Add(new Bench("AP", "async", 3, "no library: async UniTask<int>, exceptions, nothing thrown", "async ok", n => PlainUniTask.Run(n, false)));
            l.Add(new Bench("AG", "async", 3, "Guard: own Result on UniTask, await + TryGetValue guards", "async ok", n => OwnUniTask.Run(n, false, GuardCompleted)));
            l.Add(new Bench("AA", "async", 3, "Guard: own Result on Awaitable, await + TryGetValue guards", "async ok", n => OwnAwaitable.Run(n, false)));
            l.Add(new Bench("AR", "async", 3, "Railway: own fluent Bind on UniTask, static lambdas", "async ok", n => OwnUniTask.Run(n, false, FluentCompleted)));
            l.Add(new Bench("ARs", "async", 3, "Railway: own fluent Bind on UniTask, state-passing (TState)", "async ok", n => OwnUniTask.Run(n, false, FluentState)));
            l.Add(new Bench("ARc", "async", 3, "Railway: own fluent Bind on UniTask, capturing lambdas", "async ok", n => OwnUniTask.Run(n, false, FluentCapture)));
            l.Add(new Bench("AC", "async", 3, "Companion: CFE Result on UniTask, await + TryGetValue guards", "async ok", n => CfeUniTask.Run(n, false)));
            l.Add(new Bench("AF", "async", 3, "CFE fluent Bind over Task<Result<T, E>>, static lambdas", "async ok", n => CfeTask.Run(n, false)));

            // ---- async pipeline, failure at step 2 ----
            l.Add(new Bench("APf", "async-fail", 3, "no library: throw in step 2, caught by the caller of the pipeline", "async fail", n => PlainUniTask.Run(n, true)));
            l.Add(new Bench("AGf", "async-fail", 3, "Guard: own Result on UniTask", "async fail", n => OwnUniTask.Run(n, true, GuardCompleted)));
            l.Add(new Bench("AAf", "async-fail", 3, "Guard: own Result on Awaitable", "async fail", n => OwnAwaitable.Run(n, true)));
            l.Add(new Bench("ARf", "async-fail", 3, "Railway: own fluent Bind on UniTask, static lambdas", "async fail", n => OwnUniTask.Run(n, true, FluentCompleted)));
            l.Add(new Bench("ACf", "async-fail", 3, "Companion: CFE Result on UniTask", "async fail", n => CfeUniTask.Run(n, true)));
            l.Add(new Bench("AFf", "async-fail", 3, "CFE fluent Bind over Task<Result<T, E>>", "async fail", n => CfeTask.Run(n, true)));

            // ---- async pipeline that really suspends once at the first step ----
            l.Add(new Bench("SG", "async-suspended", 3, "Guard: own Result on UniTask", "async ok", n => OwnUniTask.RunSuspended(n, false)));
            l.Add(new Bench("SR", "async-suspended", 3, "Railway: own fluent Bind on UniTask, static lambdas", "async ok", n => OwnUniTask.RunSuspended(n, true)));
            l.Add(new Bench("SC", "async-suspended", 3, "Companion: CFE Result on UniTask", "async ok", CfeUniTask.RunSuspended));

            // ---- Maybe: the cost of the use-time liveness check ----
            var maybe = new List<Bench>
            {
                new Bench("M1", "maybe", 0, "own Maybe<int>.TryGetValue", "maybe", MaybeRows.RunOwnInt),
                new Bench("M2", "maybe", 0, "CFE Maybe<int>.HasValue", "maybe", MaybeRows.RunCfeInt),
                new Bench("M3", "maybe", 0, "own Maybe<string>.TryGetValue (type test, never a Unity object)", "maybe", MaybeRows.RunOwnString),
                new Bench("M4", "maybe", 0, "own Maybe<GameObject>.TryGetValue (liveness checked)", "maybe", MaybeRows.RunOwnGameObject),
                new Bench("M5", "maybe", 0, "own Maybe<IProbe>.TryGetValue, value is a MonoBehaviour (liveness checked)", "maybe", MaybeRows.RunOwnInterface),
                new Bench("M6", "maybe", 0, "CFE Maybe<GameObject>.HasValue (no liveness check)", "maybe", MaybeRows.RunCfeGameObject),
                new Bench("M7", "maybe", 0, "Companion: CFE Maybe<GameObject> + TryGetAlive helper", "maybe", MaybeRows.RunCfeGameObjectAlive),
                new Bench("M8", "maybe", 0, "no library: go != null (Unity operator)", "maybe", MaybeRows.RunRawUnityNotEquals),
                new Bench("M9", "maybe", 0, "no library: (object)go != null (misses destroyed objects)", "maybe", MaybeRows.RunRawReferenceNotNull),
                new Bench("M10", "maybe", 0, "engine-free check on GameObject (virtual Equals(null), per-T flag)", "maybe", MaybeRows.RunEngineFreeGameObject),
                new Bench("M11", "maybe", 0, "engine-free check on IProbe (runtime-type cache + Equals(null))", "maybe", MaybeRows.RunEngineFreeInterface),
            };
            foreach (Bench b in maybe)
            {
                b.Setup = MaybeRows.Setup;
                l.Add(b);
            }

            // ---- Error ----
            l.Add(new Bench("E1", "error", 0, "Error.New(code, null, kind): creation with caller file and line", "error", OwnSync.RunErrorNew));
            l.Add(new Bench("E2", "error", 0, "Error.New(...).WithContext(text): one context node", "error", OwnSync.RunErrorWithContext));
            return l;
        }

        // Delegates are created once: a method group converted inside the measured lambda would allocate per frame.
        private static readonly OwnUniTask.Pipeline GuardCompleted = static x => OwnUniTask.Guard(x, false);
        private static readonly OwnUniTask.Pipeline FluentCompleted = static x => OwnUniTask.Fluent(x, false);
        private static readonly OwnUniTask.Pipeline FluentState = OwnUniTask.FluentState;
        private static readonly OwnUniTask.Pipeline FluentCapture = OwnUniTask.FluentCapture;
    }
}
