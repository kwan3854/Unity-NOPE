// lang=10 | runtime | [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))] (.NET 6+ API)
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
namespace LangProbe.rt_pooling_async_valuetask_builder
{
    public static class Probe
    {
        [AsyncMethodBuilder(typeof(PoolingAsyncValueTaskMethodBuilder<>))]
        static async ValueTask<int> F(int x) { await Task.Yield(); return x + 1; }
        public static string Run()
        {
            int r = Task.Run(async () => { int s = 0; for (int i = 0; i < 3; i++) s += await F(i).ConfigureAwait(false); return s; }).GetAwaiter().GetResult();
            return r == 6 ? "ok" : "FAIL " + r;
        }
    }
}
