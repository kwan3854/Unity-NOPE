// lang=13 | ref struct implementing an interface, used through an allows-ref-struct generic
namespace LangProbe.c13_ref_struct_interfaces
{
    public interface IHasValue { int Value { get; } }
    public ref struct R : IHasValue { public int Value => 42; }
    public static class Probe
    {
        static int Read<T>(T x) where T : IHasValue, allows ref struct => x.Value;
        public static string Run() => Read(new R()) == 42 ? "ok" : "FAIL";
    }
}
