// Probe A: implicit conversions from T and from E on Result<T,E> (C# 9).
// Every line here compiles; the cases that do not compile live in ../negative/.
#nullable enable
using System;
using System.Threading.Tasks;

namespace Probes
{
    public interface IShape { }
    public sealed class Square : IShape { public override string ToString() => "Square"; }
    public readonly struct Code { public readonly int N; public Code(int n) { N = n; } public override string ToString() => "Code" + N; }

    public static class P_A_Implicit
    {
        static Result<int, string> FromValue() => 5;
        static Result<int, string> FromError() => "err";
        static Result<int, string> Ternary(bool b) => b ? 5 : "err";                 // C# 9 target-typed ?:
        static Result<int, string> Switch(int x) => x switch { 0 => 5, _ => "err" }; // C# 9 target-typed switch

        static async Task<Result<int, string>> AsyncValue() { await Task.CompletedTask; return 5; }
        static async Task<Result<int, string>> AsyncError() { await Task.CompletedTask; return "err"; }
        static async ValueTask<Result<int, string>> AsyncTernary(bool b) { await Task.CompletedTask; return b ? 5 : "err"; }
        static async Task<Result<int, string>> AsyncDefault() { await Task.CompletedTask; return default; }

        public static string Run()
        {
            var sb = new System.Text.StringBuilder();
            Result<int, string> r = 5; sb.Append("r=5 -> ").Append(r);
            r = "err"; sb.Append("; r=\"err\" -> ").Append(r);
            sb.Append("; ternary ").Append(Ternary(true)).Append('/').Append(Ternary(false));
            sb.Append("; switch ").Append(Switch(0)).Append('/').Append(Switch(1));

            // default is NOT a conversion: it is default(Result<int,string>) => Kind 0.
            Result<int, string> d = default; sb.Append("; default -> ").Append(d.Kind);

            // null literal: only E=string accepts null, so it silently becomes Fail(null).
            Result<int, string> n = null!; sb.Append("; null -> ").Append(n);
            Result<int, string> n2 = (string?)null!; sb.Append("; (string)null -> ").Append(n2);

            // Result<object,string>: "hello" matches E exactly (string), so it is a FAILURE, not Ok("hello").
            Result<object, string> o = "hello"; sb.Append("; Result<object,string> = \"hello\" -> ").Append(o);
            Result<object, string> o2 = (object)"hello"; sb.Append(" vs (object)\"hello\" -> ").Append(o2);

            // Numeric widening: Result<long,int> r = 5 picks E (int is exact), Result<long,int> = 5L picks T.
            Result<long, int> li = 5; sb.Append("; Result<long,int> = 5 -> ").Append(li);
            Result<long, int> li2 = 5L; sb.Append(", = 5L -> ").Append(li2);
            Result<double, int> di = 1; sb.Append("; Result<double,int> = 1 -> ").Append(di);

            // Interface-typed T: a concrete class converts (Square -> IShape is a standard conversion first).
            Result<IShape, string> s = new Square(); sb.Append("; Result<IShape,string> = new Square() -> ").Append(s);
            // ...but an expression whose static type IS the interface does not (see negative/a_interface_source.cs).

            // Struct error type: null goes to T=string.
            Result<string, Code> sc = null!; sb.Append("; Result<string,Code> = null -> ").Append(sc);

            // async: return-value conversion happens against the unwrapped type.
            sb.Append("; async ").Append(AsyncValue().GetAwaiter().GetResult())
              .Append('/').Append(AsyncError().GetAwaiter().GetResult())
              .Append('/').Append(AsyncTernary(false).GetAwaiter().GetResult())
              .Append("; async default -> ").Append(AsyncDefault().GetAwaiter().GetResult().Kind);

            // Explicit lambda target types are fine; natural types are in P_A2.
            Func<Result<int, string>> f = () => 5;
            Func<bool, Result<int, string>> g = b => { if (b) return 5; return "err"; };
            Func<Task<Result<int, string>>> h = async () => { await Task.CompletedTask; return "err"; };
            sb.Append("; lambdas ").Append(f()).Append('/').Append(g(false)).Append('/').Append(h().GetAwaiter().GetResult());

            // Task.FromResult needs the type argument: FromResult(5) is Task<int> (see negative/a_task_fromresult.cs).
            Task<Result<int, string>> t = Task.FromResult<Result<int, string>>(5);
            sb.Append("; FromResult<Result>(5) -> ").Append(t.Result);
            return sb.ToString();
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_A_Implicit
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("a_implicit", P_A_Implicit.Run);
    }
#endif
}
