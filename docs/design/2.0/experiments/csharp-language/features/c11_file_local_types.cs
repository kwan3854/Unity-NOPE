// lang=11 | file-local types
namespace LangProbe.c11_file_local_types
{
    file static class Hidden { public static int Value => 42; }
    public static class Probe
    {
        public static string Run() => Hidden.Value == 42 ? "ok" : "FAIL";
    }
}
