// lang=13 | \e escape sequence
namespace LangProbe.c13_escape_e
{
    public static class Probe { public static string Run() => "\e"[0] == (char)0x1B ? "ok" : "FAIL"; }
}
