// lang=9 | nint / nuint
namespace LangProbe.c09_native_ints
{
    public static unsafe class Probe
    {
        public static string Run() { nint a = 40; nint b = a + 2; nuint c = 1; return b == 42 && c == 1 && sizeof(nint) == System.IntPtr.Size ? "ok" : "FAIL"; }
    }
}
