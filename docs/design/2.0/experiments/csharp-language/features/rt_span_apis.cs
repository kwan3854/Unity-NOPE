// lang=8 | runtime | Span<T> APIs: stackalloc to Span, MemoryExtensions, span parsing, string.Create
using System;
namespace LangProbe.rt_span_apis
{
    public static class Probe
    {
        public static string Run()
        {
            Span<int> s = stackalloc int[4]; s.Fill(3);
            ReadOnlySpan<char> text = "a,42,b".AsSpan();
            int comma = text.IndexOf(',');
            bool parsed = int.TryParse(text.Slice(comma + 1, 2), out var n);
            string made = string.Create(3, 'z', (span, c) => span.Fill(c));
            return s[3] == 3 && parsed && n == 42 && made == "zzz" && text.SequenceEqual("a,42,b".AsSpan()) ? "ok" : "FAIL";
        }
    }
}
