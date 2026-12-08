// lang=8 | runtime | ValueTask / ValueTask<T> with async methods
using System.Threading.Tasks;
namespace LangProbe.rt_valuetask
{
    public static class Probe
    {
        static async ValueTask<int> Twice(int x) { await Task.CompletedTask; return x * 2; }
        public static string Run() { var t = Twice(21); return t.IsCompletedSuccessfully && t.Result == 42 ? "ok" : "FAIL"; }
    }
}
