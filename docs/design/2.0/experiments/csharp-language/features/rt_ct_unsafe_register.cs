// lang=7.3 | runtime | CancellationToken.UnsafeRegister (.NET 6+ API)
using System.Threading;
namespace LangProbe.rt_ct_unsafe_register
{
    public static class Probe
    {
        public static string Run()
        {
            int hit = 0;
            using (var cts = new CancellationTokenSource())
            {
                cts.Token.UnsafeRegister(s => Interlocked.Increment(ref hit), null);
                cts.Cancel();
            }
            return hit == 1 ? "ok" : "FAIL";
        }
    }
}
