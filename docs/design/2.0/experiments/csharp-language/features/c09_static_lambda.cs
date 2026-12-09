// lang=9 | static anonymous functions
using System;
namespace LangProbe.c09_static_lambda
{
    public static class Probe
    {
        public static string Run() { Func<int, int> f = static x => x + 1; return f(1) == 2 ? "ok" : "FAIL"; }
    }
}
