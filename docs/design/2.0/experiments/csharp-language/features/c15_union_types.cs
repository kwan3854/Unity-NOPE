// lang=15 | preview | union declarations (union Pet(Cat, Dog)); IUnion and UnionAttribute are declared here (not in .NET 10)
namespace System.Runtime.CompilerServices
{
    internal interface IUnion { object Value { get; } }
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
    internal sealed class UnionAttribute : Attribute { }
}
namespace LangProbe.c15_union_types
{
    public sealed record Cat(string Name);
    public sealed record Dog(string Name);
    public union Pet(Cat, Dog);
    public static class Probe
    {
        static string Describe(Pet p) => p switch { Cat c => "cat " + c.Name, Dog d => "dog " + d.Name };
        public static string Run() { Pet p = new Cat("tom"); Pet q = new Dog("rex"); return Describe(p) == "cat tom" && Describe(q) == "dog rex" ? "ok" : "FAIL"; }
    }
}
