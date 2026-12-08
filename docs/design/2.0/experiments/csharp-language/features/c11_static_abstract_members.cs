// lang=11 | static abstract and static virtual interface members (runtime feature VirtualStaticsInInterfaces)
namespace LangProbe.c11_static_abstract_members
{
    public interface IZero<TSelf> where TSelf : IZero<TSelf> { static abstract TSelf Zero { get; } static virtual string Name => "default"; }
    public readonly struct Meters : IZero<Meters> { public readonly int V; public Meters(int v) { V = v; } public static Meters Zero => new Meters(0); }
    public static class Probe
    {
        static T Get<T>() where T : IZero<T> => T.Zero;
        static string NameOf<T>() where T : IZero<T> => T.Name;
        public static string Run() => Get<Meters>().V == 0 && NameOf<Meters>() == "default" ? "ok" : "FAIL";
    }
}
