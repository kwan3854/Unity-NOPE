// lang=11 | generic math through System.Numerics.INumber<T> (.NET 7+ API)
using System.Numerics;
namespace LangProbe.c11_generic_math
{
    public static class Probe
    {
        static T Sum<T>(T[] xs) where T : INumber<T> { T s = T.Zero; foreach (var x in xs) s += x; return s; }
        public static string Run() => Sum(new[] { 1, 2, 3 }) == 6 && Sum(new[] { 0.5, 0.25 }) == 0.75 ? "ok" : "FAIL";
    }
}
