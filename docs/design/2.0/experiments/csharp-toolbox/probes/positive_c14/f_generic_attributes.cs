// Probe F (C# 14 / Unity 7): C# 11 generic attributes ([ErrorUnion<E1, E2>])
// vs C# 9 typeof(...) attribute pattern.
#nullable enable
using System;
using System.Reflection;

namespace Probes
{
    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class)]
    public sealed class ErrorUnionAttribute<E1, E2> : Attribute { }

    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class)]
    public sealed class ErrorUnionC9Attribute : Attribute
    {
        public Type E1 { get; }
        public Type E2 { get; }
        public ErrorUnionC9Attribute(Type e1, Type e2) { E1 = e1; E2 = e2; }
    }

    public readonly struct NetErr { }
    public readonly struct ParseErr { }

    [ErrorUnion<NetErr, ParseErr>]
    public readonly partial struct LoadErrorC14 { }

    [ErrorUnionC9(typeof(NetErr), typeof(ParseErr))]
    public readonly partial struct LoadErrorC9 { }

    public static class P_F_GenericAttributes
    {
        public static string Run()
        {
            var a14 = typeof(LoadErrorC14).GetCustomAttribute<ErrorUnionAttribute<NetErr, ParseErr>>();
            var a9 = typeof(LoadErrorC9).GetCustomAttribute<ErrorUnionC9Attribute>();
            return $"c14AttrPresent={a14 != null}; c9Attr=({a9?.E1.Name},{a9?.E2.Name})";
        }
    }
}
