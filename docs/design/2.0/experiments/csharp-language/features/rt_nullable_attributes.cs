// lang=9 | runtime | #nullable enable with [DoesNotReturn], [NotNullWhen], [MemberNotNull] (MemberNotNull polyfilled before .NET 5)
#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
namespace LangProbe.rt_nullable_attributes
{
    public sealed class Box
    {
        public string? Text;
        [MemberNotNull(nameof(Text))] public void Init() { Text = "t"; }
        public static bool TryGet(string? s, [NotNullWhen(true)] out string? v) { v = s; return s != null; }
        [DoesNotReturn] public static void Fail() => throw new InvalidOperationException();
    }
    public static class Probe
    {
        public static string Run()
        {
            var b = new Box(); b.Init(); int len = b.Text.Length;
            if (!Box.TryGet("abc", out var v)) Box.Fail();
            return len == 1 && v.Length == 3 ? "ok" : "FAIL";
        }
    }
}
