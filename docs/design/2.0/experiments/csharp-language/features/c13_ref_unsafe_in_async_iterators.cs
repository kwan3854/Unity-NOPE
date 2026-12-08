// lang=13 | ref locals and unsafe blocks inside async methods and iterators (not across await/yield)
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace LangProbe.c13_ref_unsafe_in_async_iterators
{
    public static class Probe
    {
        static async Task<int> A(int[] arr) { ref int r = ref arr[0]; r = 5; await Task.CompletedTask; return arr[0]; }
        static IEnumerable<int> It(int[] arr) { unsafe { fixed (int* p = arr) { *p = 7; } } yield return arr[0]; Span<int> s = arr; s[0] = 8; yield return arr[0]; }
        public static string Run()
        {
            var arr = new int[1];
            var t = A(arr);
            var list = new List<int>(It(new int[1]));
            return t.IsCompleted && t.Result == 5 && list[0] == 7 && list[1] == 8 ? "ok" : "FAIL";
        }
    }
}
