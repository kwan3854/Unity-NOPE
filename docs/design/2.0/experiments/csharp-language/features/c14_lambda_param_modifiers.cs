// lang=14 | modifiers on lambda parameters without types
namespace LangProbe.c14_lambda_param_modifiers
{
    public delegate bool TryParse<T>(string text, out T result);
    public static class Probe { public static string Run() { TryParse<int> p = (text, out result) => int.TryParse(text, out result); return p("42", out var v) && v == 42 ? "ok" : "FAIL"; } }
}
