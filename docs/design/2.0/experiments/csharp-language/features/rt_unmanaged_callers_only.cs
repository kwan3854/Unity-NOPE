// lang=9 | runtime | [UnmanagedCallersOnly] method called through delegate* unmanaged (.NET 5+ API)
using System.Runtime.InteropServices;
namespace LangProbe.rt_unmanaged_callers_only
{
    public static unsafe class Probe
    {
        [UnmanagedCallersOnly] static int Twice(int x) => x * 2;
        public static string Run() { delegate* unmanaged<int, int> f = &Twice; return f(21) == 42 ? "ok" : "FAIL"; }
    }
}
