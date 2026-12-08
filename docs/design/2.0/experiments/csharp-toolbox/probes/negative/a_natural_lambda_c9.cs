// Negative Probe A5 (C# 9): Natural lambda type does not exist in C# 9 -> CS0815
#nullable enable
namespace Probes.Neg
{
    public static class A_NaturalLambdaC9
    {
        public static void M()
        {
            var f = () => Result<int, string>.Ok(5);
            _ = f;
        }
    }
}
