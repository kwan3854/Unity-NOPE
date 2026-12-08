// Negative Probe E1 (C# 9): Static abstract interface members require C# 11 -> CS8936 / CS8703 / CS8370
#nullable enable
using System;
namespace Probes.Neg
{
    public interface IErrC9<TSelf> where TSelf : IErrC9<TSelf>
    {
        static abstract TSelf FromException(Exception e);
    }
}
