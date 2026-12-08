// lang=9 | [SkipLocalsInit] (needs -unsafe; attribute is .NET 5+, polyfilled on netstandard2.1)
using System;
using System.Runtime.CompilerServices;
namespace LangProbe.c09_skip_locals_init
{
    public static class Probe
    {
        [SkipLocalsInit]
        static int Sum()
        {
            Span<int> buf = stackalloc int[16];
            for (int i = 0; i < buf.Length; i++) buf[i] = i;
            int s = 0; foreach (var v in buf) s += v; return s;
        }
        public static string Run() => Sum() == 120 ? "ok" : "FAIL";
    }
}
