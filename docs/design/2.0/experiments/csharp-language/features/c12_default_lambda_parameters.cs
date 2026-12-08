// lang=12 | default lambda parameters and params in lambdas
namespace LangProbe.c12_default_lambda_parameters
{
    public static class Probe
    {
        public static string Run() { var f = (int x = 5) => x + 1; var g = (params int[] xs) => xs.Length; return f() == 6 && g(1, 2) == 2 ? "ok" : "FAIL"; }
    }
}
