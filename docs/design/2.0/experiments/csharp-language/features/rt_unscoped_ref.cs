// lang=11 | runtime | [UnscopedRef] on a struct member returning a ref to a field (attribute polyfilled before .NET 7)
using System.Diagnostics.CodeAnalysis;
namespace LangProbe.rt_unscoped_ref
{
    public struct Holder { public int Value; [UnscopedRef] public ref int Ref => ref Value; }
    public static class Probe { public static string Run() { var h = new Holder(); h.Ref = 42; return h.Value == 42 ? "ok" : "FAIL"; } }
}
