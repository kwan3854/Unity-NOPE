// lang=13 | [OverloadResolutionPriority] (attribute polyfilled before .NET 9); without it Pick(1) binds to Pick(int)
using System.Runtime.CompilerServices;
namespace LangProbe.c13_overload_resolution_priority
{
    public static class Api
    {
        public static string Pick(int x) => "int";
        [OverloadResolutionPriority(1)] public static string Pick(long x) => "long";
    }
    public static class Probe { public static string Run() { var r = Api.Pick(1); return r == "long" ? "ok" : "FAIL attribute ignored, picked " + r; } }
}
