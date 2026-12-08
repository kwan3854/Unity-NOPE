// lang=11 | generic attributes, read back through reflection
using System;
namespace LangProbe.c11_generic_attributes
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TagAttribute<T> : Attribute { public Type Arg => typeof(T); }
    [Tag<int>] public sealed class Tagged { }
    public static class Probe
    {
        public static string Run()
        {
            var attrs = typeof(Tagged).GetCustomAttributes(false);
            return attrs.Length == 1 && attrs[0] is TagAttribute<int> t && t.Arg == typeof(int) ? "ok" : "FAIL attrs=" + attrs.Length;
        }
    }
}
