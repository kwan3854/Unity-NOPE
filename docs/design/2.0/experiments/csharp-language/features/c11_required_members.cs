// lang=11 | required members (RequiredMemberAttribute, CompilerFeatureRequiredAttribute polyfilled on netstandard2.1)
using System.Diagnostics.CodeAnalysis;
namespace LangProbe.c11_required_members
{
    public sealed class Options
    {
        public required string Name { get; init; }
        public required int Count;
        public Options() { }
        [SetsRequiredMembers] public Options(string n) { Name = n; Count = 1; }
    }
    public static class Probe
    {
        public static string Run() { var o = new Options { Name = "x", Count = 2 }; var p = new Options("y"); return o.Count + p.Count == 3 ? "ok" : "FAIL"; }
    }
}
