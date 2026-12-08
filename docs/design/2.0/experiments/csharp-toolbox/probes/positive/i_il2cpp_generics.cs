// Probe I (C# 9, Unity 6 & Unity 7 IL2CPP verification probe):
// Exercises IL2CPP generic-sharing / Full Generic Sharing (FGS) edge cases relevant to NOPE 2.0:
//   1. Value-type x Value-type, Value-type x Ref-type, Ref-type x Value-type, Ref-type x Ref-type Result<T, E>
//   2. Nested generic structs (Result<Maybe<int>, Code>, Result<(int, float), SmallErr>)
//   3. Constrained interface dispatch on value-type generic (`where E : struct, IErrCode`) — no boxing
//   4. Per-closed-generic static constructor / static readonly field (like ShortCircuit<TAwaiter>.Is)
//   5. Generic virtual / interface method invocation on structs (classic AOT trap pre-FGS)
#nullable enable
using System;

namespace Probes
{
    public interface IErrCode
    {
        int ToCode();
    }

    public readonly struct SmallErr : IErrCode
    {
        public readonly byte Tag;
        public readonly short Sub;
        public SmallErr(byte tag, short sub) { Tag = tag; Sub = sub; }
        public int ToCode() => (Tag << 8) | (ushort)Sub;
        public override string ToString() => $"SmallErr({Tag},{Sub})";
    }

    public readonly struct BigErr : IErrCode
    {
        public readonly long A, B, C, D;
        public BigErr(long a, long b, long c, long d) { A = a; B = b; C = c; D = d; }
        public int ToCode() => (int)(A ^ B ^ C ^ D);
        public override string ToString() => $"BigErr({A})";
    }

    public interface IResultMapper
    {
        Result<U, E> Apply<T, U, E>(Result<T, E> input, Func<T, U> f);
    }

    public sealed class GenericVirtualMapper : IResultMapper
    {
        public Result<U, E> Apply<T, U, E>(Result<T, E> input, Func<T, U> f) => input.Map(f);
    }

    internal static class GenericStaticProbe<T>
    {
        public static readonly bool IsValue = typeof(T).IsValueType;
        public static readonly bool ImplementsErr = typeof(IErrCode).IsAssignableFrom(typeof(T));
    }

    public static class P_I_Il2CppGenerics
    {
        // Constrained struct call (no boxing under JIT or IL2CPP specialized; FGS uses shared thunk)
        static int ExtractCode<T, E>(Result<T, E> r) where E : struct, IErrCode =>
            r.TryGetValue(out _, out var e) ? 0 : e.ToCode();

        public static string Run()
        {
            Result<int, SmallErr> vv = new SmallErr(2, 5);
            Result<int, string> vr = 10;
            Result<string, BigErr> rv = new BigErr(1, 2, 4, 8);
            Result<string, string> rr = Result<string, string>.Ok("hi");
            Result<Maybe<int>, Code> nested = Result<Maybe<int>, Code>.Ok(7);

            IResultMapper mapper = new GenericVirtualMapper();
            var mapped = mapper.Apply(vr, x => (double)x * 1.5);
            var mappedStruct = mapper.Apply(vv, x => new SmallErr((byte)x, 1));

            int c1 = ExtractCode(vv);
            int c2 = ExtractCode(rv);
            bool s1 = GenericStaticProbe<SmallErr>.ImplementsErr && GenericStaticProbe<SmallErr>.IsValue;
            bool s2 = !GenericStaticProbe<string>.ImplementsErr && !GenericStaticProbe<string>.IsValue;

            return $"vv={vv}(code={c1}); vr={vr}->mapped={mapped}; rv={rv}(code={c2}); "
                 + $"rr={rr}; nested={nested}; mappedStruct={mappedStruct}; staticOk={s1 && s2}";
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_I_Il2CppGenerics
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("i_il2cpp_generics", P_I_Il2CppGenerics.Run);
    }
#endif
}
