// Negative Probe B2: Switch expression over closed class hierarchy (no discard arm) -> CS8509
#nullable enable
namespace Probes.Neg
{
    public abstract class ClosedErr
    {
        private ClosedErr() { }
        public sealed class Net : ClosedErr { }
        public sealed class Parse : ClosedErr { }
    }

    public static class B_SwitchClassNonExhaustive
    {
        public static int M(ClosedErr e) => e switch
        {
            ClosedErr.Net => 1,
            ClosedErr.Parse => 2,
        };
    }
}
