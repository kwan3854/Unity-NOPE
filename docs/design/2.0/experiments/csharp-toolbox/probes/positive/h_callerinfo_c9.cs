// Probe H (C# 9 & C# 14): Caller info attributes ([CallerFilePath], [CallerLineNumber], [CallerMemberName])
// AND [CallerArgumentExpression] behavior in C# 9 vs C# 10+.
//
// In Unity 6 (C# 9, netstandard2.1): CallerArgumentExpressionAttribute is NOT in netstandard.dll,
// but Unity 6's Roslyn 4.3.1 does NOT gate it to -langversion:10.0, so an internal polyfill IS
// populated automatically at compile time even under -langversion:9.0 (including across assemblies!).
// In Unity 7 (C# 14, .NET 10): CallerArgumentExpressionAttribute IS in System.Private.CoreLib
// and the compiler automatically populates the argument expression string at compile time!
#nullable enable
using System;
using System.IO;
using System.Runtime.CompilerServices;

#if !NETCOREAPP3_0_OR_GREATER
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
    internal sealed class CallerArgumentExpressionAttribute : Attribute
    {
        public string ParameterName { get; }
        public CallerArgumentExpressionAttribute(string parameterName) => ParameterName = parameterName;
    }
}
#endif

namespace Probes
{
    public readonly struct ErrorSite
    {
        public readonly string Message;
        public readonly string Member;
        public readonly string File;
        public readonly int Line;
        public readonly string Expr;

        public ErrorSite(string message, string member, string file, int line, string expr)
        {
            Message = message; Member = member; File = file; Line = line; Expr = expr;
        }
    }

    public static class P_H_CallerInfo
    {
        public static ErrorSite Capture(
            bool condition,
            string message,
            [CallerMemberName] string member = "",
            [CallerFilePath] string file = "",
            [CallerLineNumber] int line = 0,
            [CallerArgumentExpression("condition")] string expr = "")
        {
            return new ErrorSite(message, member, file, line, expr);
        }

        public static string Run()
        {
            int hp = -5;
            var site = Capture(hp > 0, "hp must be positive");
            bool exprPopulated = !string.IsNullOrEmpty(site.Expr);
            bool pathLeaksAbsolute = Path.IsPathRooted(site.File);
            string fileBase = Path.GetFileName(site.File);

            long alloc = -1;
#if !UNITY_5_3_OR_NEWER
            for (int i = 0; i < 2000; i++) _ = Capture(hp > 0, "hp");
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20_000; i++) _ = Capture(hp > 0, "hp");
            alloc = (GC.GetAllocatedBytesForCurrentThread() - before) / 20_000;
#endif
            return $"member={site.Member}; fileBase={fileBase}; line={site.Line}; "
                 + $"expr=\"{site.Expr}\"(populated={exprPopulated}); "
                 + $"absPath={pathLeaksAbsolute}; allocB={alloc}";
        }
    }

#if UNITY_5_3_OR_NEWER
    static class Reg_H_CallerInfo
    {
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void R() => ProbeRegistry.Add("h_callerinfo_c9", P_H_CallerInfo.Run);
    }
#endif
}
