// Probe D (C# 9): `ref struct` stack-only validation error accumulator.
// Zero heap allocation when validation succeeds (and stack-only buffer when accumulating errors).
#nullable enable
using System;

namespace Probes
{
    public ref struct ErrorCollector
    {
        private readonly Span<int> _codes;
        private int _count;

        public ErrorCollector(Span<int> buffer)
        {
            _codes = buffer;
            _count = 0;
        }

        public int Count => _count;
        public bool HasErrors => _count > 0;

        public void Add(int code)
        {
            if (_count < _codes.Length)
                _codes[_count++] = code;
        }

        public ReadOnlySpan<int> Codes => _codes.Slice(0, _count);
    }

    public static class P_D_RefStructC9
    {
        static Result<int, int> Validate(string name, int level)
        {
            Span<int> buf = stackalloc int[4];
            var errors = new ErrorCollector(buf);
            if (string.IsNullOrEmpty(name)) errors.Add(101);
            if (level < 1 || level > 100) errors.Add(102);

            if (errors.HasErrors)
                return Result<int, int>.Fail(errors.Count * 1000 + errors.Codes[0]);
            return Result<int, int>.Ok(level);
        }

        public static string Run()
        {
            var rOk = Validate("Ann", 7);
            var rBad = Validate("", 0);
            long alloc = -1;
#if !UNITY_5_3_OR_NEWER
            for (int i = 0; i < 2000; i++) _ = Validate("Ann", 7);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20_000; i++) _ = Validate((i & 1) == 0 ? "Ann" : "", (i & 1) == 0 ? 7 : 0);
            alloc = (GC.GetAllocatedBytesForCurrentThread() - before) / 20_000;
#endif
            return $"ok={rOk}; bad={rBad}; allocB={alloc}";
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_D_RefStructC9
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("d_refstruct_c9", P_D_RefStructC9.Run);
    }
#endif
}
