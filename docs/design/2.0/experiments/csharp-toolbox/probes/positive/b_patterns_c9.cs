// Probe B (C# 9): Deconstruction, property patterns, positional patterns, and switch expressions.
// Compatible with Unity 6 (-langversion:9.0) and Unity 7 (-langversion:14.0).
#nullable enable
using System;

namespace Probes
{
    public static class P_B_PatternsC9
    {
        static string PropertyPattern(Result<int, string> r) =>
            r is { IsSuccess: true, Value: var v } ? $"ok:{v}" : $"err:{r.Error}";

        static string PositionalPattern(Result<int, string> r) =>
            r is (true, var v, _) ? $"ok:{v}" : $"err:{r.Error}";

        // Even though ResultKind only has Failure (0) and Success (1), or IsSuccess is bool,
        // C# switch expressions require a discard `_` arm for ResultKind enum (see negative/b_switch_nonexhaustive.cs -> CS8509).
        static string SwitchBoolDeconstruct(Result<int, string> r) => r switch
        {
            (true, var v, _) => $"ok:{v}",
            (false, _, var e) => $"err:{e}",
        };

        static string SwitchKindWithDiscard(Result<int, string> r) => r.Kind switch
        {
            ResultKind.Success => $"ok:{r.Value}",
            ResultKind.Failure => $"err:{r.Error}",
            _ => throw new InvalidOperationException("unreachable"),
        };

        // Relational & combinator patterns (C# 9) combined with property pattern
        static string RelationalCheck(Result<int, string> r) => r switch
        {
            { IsSuccess: true, Value: >= 1 and <= 100 } => "valid-level",
            { IsSuccess: true, Value: var v } => $"out-of-range:{v}",
            { IsSuccess: false, Error: var e } => $"err:{e}",
        };

        public static string Run()
        {
            Result<int, string> ok = 42;
            Result<int, string> bad = "oops";
            Result<int, string> high = 200;

            var (isOk, val, err) = ok;
            return $"deconstruct=({isOk},{val},{err ?? "null"}); "
                 + $"prop={PropertyPattern(ok)}/{PropertyPattern(bad)}; "
                 + $"pos={PositionalPattern(ok)}/{PositionalPattern(bad)}; "
                 + $"swBool={SwitchBoolDeconstruct(ok)}/{SwitchBoolDeconstruct(bad)}; "
                 + $"swKind={SwitchKindWithDiscard(ok)}/{SwitchKindWithDiscard(bad)}; "
                 + $"rel={RelationalCheck(ok)}/{RelationalCheck(high)}/{RelationalCheck(bad)}";
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_B_PatternsC9
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("b_patterns_c9", P_B_PatternsC9.Run);
    }
#endif
}
