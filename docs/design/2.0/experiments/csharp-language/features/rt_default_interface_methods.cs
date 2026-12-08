// lang=8 | runtime | default interface methods (runtime feature DefaultImplementationsOfInterfaces)
namespace LangProbe.rt_default_interface_methods
{
    public interface IGreeter { string Name { get; } string Greet() => "hi " + Name; }
    public sealed class G : IGreeter { public string Name => "x"; }
    public static class Probe { public static string Run() { IGreeter g = new G(); return g.Greet() == "hi x" ? "ok" : "FAIL"; } }
}
