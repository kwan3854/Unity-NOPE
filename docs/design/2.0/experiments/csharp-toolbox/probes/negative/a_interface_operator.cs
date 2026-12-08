// Negative Probe A3: Defining an explicit/implicit conversion operator from an interface directly -> CS0552
#nullable enable
namespace Probes.Neg
{
    public interface IErr { }
    public readonly struct ConcreteRes
    {
        public static implicit operator ConcreteRes(IErr e) => default;
    }
}
