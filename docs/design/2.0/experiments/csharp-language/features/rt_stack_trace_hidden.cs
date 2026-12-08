// lang=7.3 | runtime | [StackTraceHidden] hides a frame from Exception.StackTrace (.NET 6+ public API)
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
namespace LangProbe.rt_stack_trace_hidden
{
    public static class Probe
    {
        [StackTraceHidden, MethodImpl(MethodImplOptions.NoInlining)] static void HiddenThrower() => throw new InvalidOperationException("x");
        public static string Run()
        {
            try { HiddenThrower(); return "FAIL no throw"; }
            catch (InvalidOperationException e) { return e.StackTrace != null && !e.StackTrace.Contains("HiddenThrower") ? "ok" : "FAIL frame visible: " + (e.StackTrace ?? "null").Split('\n')[0]; }
        }
    }
}
