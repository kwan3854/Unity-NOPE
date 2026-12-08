// lang=10 | [AsyncMethodBuilder] on a method (uses AsyncValueTaskMethodBuilder<T>, present in netstandard2.1)
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
namespace LangProbe.c10_async_method_builder
{
    public static class Probe
    {
        [AsyncMethodBuilder(typeof(AsyncValueTaskMethodBuilder<>))]
        static async ValueTask<int> Compute() { await Task.CompletedTask; return 42; }
        public static string Run() { var t = Compute(); return t.IsCompleted && t.Result == 42 ? "ok" : "FAIL"; }
    }
}
