// lang=11 | auto-default structs, nameof(parameter) in attributes, newlines in interpolations
namespace LangProbe.c11_auto_default_struct
{
    public struct S { public int A; public int B; public S(int a) { A = a; } }
    public static class Probe
    {
        public static string Run()
        {
            var s = new S(3);
            string t = $"{s.A +
                s.B}";
            return s.B == 0 && t == "3" ? "ok" : "FAIL";
        }
    }
}
