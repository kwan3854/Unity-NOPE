// lang=10 | lambda natural type, explicit return type, attributes on lambdas
namespace LangProbe.c10_lambda_natural_type
{
    public static class Probe
    {
        public static string Run() { var f = (int x) => x * 2; var g = object (bool b) => b ? 1 : "s"; return f(2) == 4 && g(true) is int ? "ok" : "FAIL"; }
    }
}
