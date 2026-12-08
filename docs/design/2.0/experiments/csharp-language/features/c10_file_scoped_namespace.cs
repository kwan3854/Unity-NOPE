// lang=10 | file-scoped namespace
namespace LangProbe.c10_file_scoped_namespace;

public static class Probe
{
    public static string Run() => typeof(Probe).Namespace == "LangProbe.c10_file_scoped_namespace" ? "ok" : "FAIL";
}
