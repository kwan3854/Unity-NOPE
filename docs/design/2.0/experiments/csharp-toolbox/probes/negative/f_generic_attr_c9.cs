// Negative Probe F1 (C# 9): Generic attributes require C# 11 -> CS8936 / CS0698
#nullable enable
using System;
namespace Probes.Neg
{
    public sealed class ErrorUnionAttr<E1, E2> : Attribute { }
}
