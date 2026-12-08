// lang=7.3 | runtime | System.Runtime.CompilerServices.Unsafe (As, SizeOf, Add)
using System.Runtime.CompilerServices;
namespace LangProbe.rt_unsafe_as
{
    public static class Probe
    {
        public static string Run()
        {
            object o = "text"; string s = Unsafe.As<object, string>(ref o);
            int[] a = { 1, 2, 3 }; ref int third = ref Unsafe.Add(ref a[0], 2);
            return s == "text" && third == 3 && Unsafe.SizeOf<long>() == 8 ? "ok" : "FAIL";
        }
    }
}
