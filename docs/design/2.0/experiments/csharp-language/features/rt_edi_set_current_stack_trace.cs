// lang=7.3 | runtime | ExceptionDispatchInfo.SetCurrentStackTrace (.NET 5+ API)
using System;
using System.Runtime.ExceptionServices;
namespace LangProbe.rt_edi_set_current_stack_trace
{
    public static class Probe
    {
        public static string Run() { var e = ExceptionDispatchInfo.SetCurrentStackTrace(new InvalidOperationException("x")); return e.StackTrace != null && e.StackTrace.Contains("Run") ? "ok" : "FAIL trace=" + e.StackTrace; }
    }
}
