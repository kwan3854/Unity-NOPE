// Negative Probe D1 (C# 9): ref struct cannot be used as a generic type argument -> CS0306
#nullable enable
using System;
namespace Probes.Neg
{
    public static class D_RefStructGenericC9
    {
        public static void M()
        {
            Result<ReadOnlySpan<char>, string> r = default;
            _ = r;
        }
    }
}
