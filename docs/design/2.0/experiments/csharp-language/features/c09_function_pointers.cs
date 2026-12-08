// lang=9 | managed function pointers delegate*<int,int> (needs -unsafe)
namespace LangProbe.c09_function_pointers
{
    public static unsafe class Probe
    {
        static int Twice(int x) => x * 2;
        public static string Run()
        {
            delegate*<int, int> f = &Twice;
            return f(21) == 42 ? "ok" : "FAIL";
        }
    }
}
