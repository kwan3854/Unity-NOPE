// Probe C (C# 9): TryGetValue(out T, out E) idiom with [MaybeNullWhen] nullable flow analysis,
// arity-2 early return, `using` / `try-finally` safety, and zero-allocation check.
#nullable enable
using System;

namespace Probes
{
    public static class P_C_TryGetValue
    {
        private sealed class CleanupFlag : IDisposable
        {
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        static Result<string, string> Step1(bool fail) => fail ? Result<string, string>.Fail("s1") : Result<string, string>.Ok("hello");
        static Result<int, string> Step2(string s, bool fail) => fail ? Result<int, string>.Fail("s2") : Result<int, string>.Ok(s.Length);

        // Notice: with [MaybeNullWhen(false)] out T and [MaybeNullWhen(true)] out E,
        // `s.Length` (in the happy branch) and `err.Length` (in the error branch) BOTH compile
        // with #nullable enable and ZERO CS8602 warnings!
        static Result<int, string> Pipeline(bool fail1, bool fail2, CleanupFlag flag)
        {
            using (flag)
            {
                if (!Step1(fail1).TryGetValue(out var s, out var e1))
                    return $"failed:{e1.Length}:{e1}";

                if (!Step2(s, fail2).TryGetValue(out var len, out var e2))
                    return $"failed:{e2.Length}:{e2}";

                return len + s.Length;
            }
        }

        // Works for arbitrary Result<T, E> arity (no single-error limitation like AsyncMethodBuilder!)
        static Result<int, Code> Arity2Pipeline(bool fail)
        {
            Result<int, Code> r = fail ? Result<int, Code>.Fail(new Code(404)) : Result<int, Code>.Ok(10);
            if (!r.TryGetValue(out var v, out var code))
                return code;
            return v * 2;
        }

        public static string Run()
        {
            var f1 = new CleanupFlag();
            var rOk = Pipeline(false, false, f1);
            var f2 = new CleanupFlag();
            var rFail1 = Pipeline(true, false, f2);
            var f3 = new CleanupFlag();
            var rFail2 = Pipeline(false, true, f3);
            var a2Ok = Arity2Pipeline(false);
            var a2Fail = Arity2Pipeline(true);

            // Allocation check on hot loop (using struct-only path, no CleanupFlag allocation)
            long alloc = -1;
#if !UNITY_5_3_OR_NEWER
            for (int i = 0; i < 2000; i++) _ = Arity2Pipeline((i & 1) == 0);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20_000; i++) _ = Arity2Pipeline((i & 1) == 0);
            alloc = (GC.GetAllocatedBytesForCurrentThread() - before) / 20_000;
#endif
            return $"ok={rOk}(disposed={f1.Disposed}); fail1={rFail1}(disposed={f2.Disposed}); "
                 + $"fail2={rFail2}(disposed={f3.Disposed}); arity2={a2Ok}/{a2Fail}; allocB={alloc}";
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_C_TryGetValue
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("c_trygetvalue", P_C_TryGetValue.Run);
    }
#endif
}
