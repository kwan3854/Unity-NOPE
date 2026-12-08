// lang=11 | >>> operator, user-defined checked operators
namespace LangProbe.c11_unsigned_shift_and_checked_ops
{
    public readonly struct M
    {
        public readonly int V; public M(int v) { V = v; }
        public static M operator +(M a, M b) => new M(a.V + b.V);
        public static M operator checked +(M a, M b) => new M(checked(a.V + b.V));
    }
    public static class Probe
    {
        public static string Run()
        {
            int neg = -16;
            bool shift = (neg >>> 28) == 15;
            bool threw = false;
            try { var r = checked(new M(int.MaxValue) + new M(1)); } catch (System.OverflowException) { threw = true; }
            return shift && threw ? "ok" : "FAIL shift=" + shift + " threw=" + threw;
        }
    }
}
