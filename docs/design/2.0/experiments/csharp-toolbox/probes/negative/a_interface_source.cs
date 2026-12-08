// Negative Probe A2: Expression statically typed as an interface cannot trigger user-defined
// implicit conversion to Result<IShape, string> (C# spec §10.5.3 forbids user-defined conversions from/to interfaces) -> CS0029
#nullable enable
namespace Probes.Neg
{
    public interface IShape { }
    public sealed class Square : IShape { }

    public static class A_InterfaceSource
    {
        public static Result<IShape, string> M(IShape s) => s;
    }
}
