// lang=9 | [ModuleInitializer] runs before first access to the module (needs polyfill on netstandard2.1)
using System.Runtime.CompilerServices;
namespace LangProbe.c09_module_initializer
{
    public static class Probe
    {
        internal static int Value;
        [ModuleInitializer]
        internal static void Init() { Value = 42; }
        public static string Run() => Value == 42 ? "ok" : "FAIL initializer did not run (Value=" + Value + ")";
    }
}
