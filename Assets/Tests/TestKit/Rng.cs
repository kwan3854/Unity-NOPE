namespace NOPE.TestKit
{
    /// <summary>
    /// Deterministic pseudo-random source (SplitMix64). It does not use System.Random, whose sequence
    /// is not the same on every runtime: a seed gives the same sequence on Mono, IL2CPP and CoreCLR.
    /// </summary>
    public sealed class Rng
    {
        private ulong _state;

        public Rng(ulong seed)
        {
            _state = seed;
        }

        public ulong NextUInt64()
        {
            unchecked
            {
                var z = _state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform in [0, exclusiveMax).</summary>
        public int Next(int exclusiveMax)
        {
            return (int)(NextUInt64() % (ulong)exclusiveMax);
        }

        public bool NextBool() => (NextUInt64() & 1UL) == 1UL;
    }
}
