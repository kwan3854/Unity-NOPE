// lang=14 | extension properties
namespace LangProbe.c14_extension_properties
{
    public static class Ext { extension(string s) { public bool IsBlank => s.Trim().Length == 0; public int Doubled { get { return s.Length * 2; } } } }
    public static class Probe { public static string Run() => "  ".IsBlank && "abc".Doubled == 6 ? "ok" : "FAIL"; }
}
