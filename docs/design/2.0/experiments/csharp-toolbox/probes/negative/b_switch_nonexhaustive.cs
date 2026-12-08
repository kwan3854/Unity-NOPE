// Negative Probe B1: Switch expression over enum ResultKind without `_` arm -> CS8509 (non-exhaustive warning)
#nullable enable
namespace Probes.Neg
{
    public static class B_SwitchNonExhaustive
    {
        public static int M(Result<int, string> r) => r.Kind switch
        {
            ResultKind.Success => r.Value,
            ResultKind.Failure => -1,
        };
    }
}
