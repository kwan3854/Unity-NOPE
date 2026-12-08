// lang=10 | global using directive (applies to the whole assembly)
global using LangProbeGlobalSb = System.Text.StringBuilder;
namespace LangProbe.c10_global_using
{
    public static class Probe
    {
        public static string Run() { var sb = new LangProbeGlobalSb(); sb.Append("ok"); return sb.ToString(); }
    }
}
