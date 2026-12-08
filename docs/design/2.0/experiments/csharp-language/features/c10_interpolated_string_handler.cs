// lang=10 | custom interpolated string handler (attribute polyfilled on netstandard2.1)
using System.Runtime.CompilerServices;
using System.Text;
namespace LangProbe.c10_interpolated_string_handler
{
    [InterpolatedStringHandler]
    public ref struct CountingHandler
    {
        private StringBuilder _sb; public int Holes;
        public CountingHandler(int literalLength, int formattedCount) { _sb = new StringBuilder(literalLength); Holes = 0; }
        public void AppendLiteral(string s) => _sb.Append(s);
        public void AppendFormatted<T>(T value) { Holes++; _sb.Append(value); }
        public string Text => _sb.ToString();
    }
    public static class Probe
    {
        static string Log(ref CountingHandler h) => h.Holes + ":" + h.Text;
        public static string Run() { int a = 1; string b = "x"; var r = Log($"a={a} b={b}"); return r == "2:a=1 b=x" ? "ok" : "FAIL " + r; }
    }
}
