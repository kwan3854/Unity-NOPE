// PlayerRunner's report line for the SerializableMaybe<T> round trip (#85; SerializableMaybeRoundTrip.cs).
// Copied by setup.sh into the variants that hold NOPE; without this file, the partial method does not exist.
namespace PositioningBench
{
    public sealed partial class PlayerRunner
    {
        static partial void SerializableMaybeCheck(ref string line)
        {
            SerializableMaybeRoundTrip roundTrip = SerializableMaybeRoundTrip.Instance;
            line = roundTrip == null ? "FAILED: the scene holds no SerializableMaybeRoundTrip" : roundTrip.Check();
        }
    }
}
