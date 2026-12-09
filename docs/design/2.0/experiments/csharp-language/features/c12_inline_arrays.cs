// lang=12 | inline arrays (runtime feature; attribute polyfilled on netstandard2.1)
using System.Runtime.CompilerServices;
namespace LangProbe.c12_inline_arrays
{
    [InlineArray(4)]
    public struct Buffer4 { private int _e0; }
    public static unsafe class Probe
    {
        public static string Run()
        {
            int size = sizeof(Buffer4);
            if (size != 16) return "FAIL sizeof(Buffer4)=" + size + " (runtime ignores [InlineArray])";
            var b = new Buffer4();
            for (int i = 0; i < 4; i++) b[i] = i + 1;
            int s = 0; foreach (var v in b) s += v;
            return s == 10 ? "ok" : "FAIL sum=" + s;
        }
    }
}
