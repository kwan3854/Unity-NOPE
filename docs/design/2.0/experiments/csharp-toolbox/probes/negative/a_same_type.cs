// Negative Probe A1: Result<int, int> implicit conversion ambiguity -> CS0457
#nullable enable
namespace Probes.Neg
{
    public static class A_SameType
    {
        public static Result<int, int> M() => 5;
    }
}
