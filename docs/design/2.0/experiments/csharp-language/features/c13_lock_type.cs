// lang=13 | System.Threading.Lock with the lock statement (.NET 9+ API)
using System.Threading;
namespace LangProbe.c13_lock_type
{
    public static class Probe
    {
        static readonly Lock Gate = new Lock();
        public static string Run() { int x = 0; lock (Gate) { x = Gate.IsHeldByCurrentThread ? 1 : 2; } return x == 1 && !Gate.IsHeldByCurrentThread ? "ok" : "FAIL"; }
    }
}
