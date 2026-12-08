// lang=11 | numeric IntPtr: nint is System.IntPtr with arithmetic on IntPtr itself (runtime feature NumericIntPtr)
using System;
namespace LangProbe.c11_numeric_intptr
{
    public static class Probe
    {
        public static string Run() { IntPtr a = 40; IntPtr b = a * 2 + 2; return b == 82 && typeof(nint) == typeof(IntPtr) ? "ok" : "FAIL"; }
    }
}
