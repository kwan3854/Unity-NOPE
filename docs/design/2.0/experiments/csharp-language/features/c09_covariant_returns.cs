// lang=9 | covariant return types (runtime feature CovariantReturnsOfClasses)
namespace LangProbe.c09_covariant_returns
{
    public class Animal { public virtual Animal Self() => this; }
    public class Cat : Animal { public override Cat Self() => this; public string Meow => "meow"; }
    public static class Probe
    {
        public static string Run() { Animal a = new Cat(); Cat c = new Cat().Self(); return a.Self() is Cat && c.Meow == "meow" ? "ok" : "FAIL"; }
    }
}
