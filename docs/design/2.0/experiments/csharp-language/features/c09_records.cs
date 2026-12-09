// lang=9 | record class: value equality, with-expression, ToString (needs IsExternalInit)
namespace LangProbe.c09_records
{
    public record Person(string Name, int Age);
    public static class Probe
    {
        public static string Run()
        {
            var a = new Person("A", 1);
            var b = a with { Age = 2 };
            var c = new Person("A", 2);
            return b == c && !ReferenceEquals(b, c) && a.ToString() == "Person { Name = A, Age = 1 }" ? "ok" : "FAIL " + a + " " + b;
        }
    }
}
