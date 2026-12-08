// Negative Probe A6 (C# 14): Natural lambda type cannot infer Result<int, string> across heterogeneous return branches -> CS8917
#nullable enable
namespace Probes.Neg
{
    public static class A_NaturalLambdaC14
    {
        public static void M()
        {
            var f = (bool b) =>
            {
                if (b) return 5;
                return "err";
            };
            _ = f;
        }
    }
}
