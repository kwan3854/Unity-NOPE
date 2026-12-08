// lang=10 | [CallerArgumentExpression] (attribute polyfilled on netstandard2.1)
using System.Runtime.CompilerServices;
namespace LangProbe.c10_caller_argument_expression
{
    public static class Probe
    {
        static string Expr(bool condition, [CallerArgumentExpression("condition")] string text = null) => text;
        public static string Run() { int x = 3; var t = Expr(x > 2); return t == "x > 2" ? "ok" : "FAIL got '" + t + "'"; }
    }
}
