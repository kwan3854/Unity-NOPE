using System;
using System.Collections.Generic;

namespace NOPE.Regression.Harness
{
    /// <summary>
    /// Where a scenario must allocate exactly 0 bytes: the catalogue's side of baseline.json's <c>zero_allocation</c>,
    /// which the report compares with what each variant ran. A mark holds on every framework (<c>true</c>), on none
    /// (<c>false</c>), or on the CoreCLR frameworks it lists (<c>["net9.0"]</c>): one runtime's JIT can remove an
    /// allocation that the other keeps (.NET 9 puts some boxes that do not escape on the stack, .NET 8 does not). A
    /// bool converts, so <c>true</c> and <c>false</c> read as they always did.
    /// </summary>
    public readonly struct ZeroAllocation
    {
        private readonly string[] _frameworks;

        private ZeroAllocation(bool everywhere, string[] frameworks)
        {
            Everywhere = everywhere;
            _frameworks = frameworks;
        }

        /// <summary>0 bytes on every framework (baseline.json: <c>true</c>).</summary>
        public static ZeroAllocation All => new ZeroAllocation(true, null);

        /// <summary>No mark (baseline.json: <c>false</c>).</summary>
        public static ZeroAllocation None => default;

        /// <summary>
        /// 0 bytes on the frameworks listed (<c>On("net9.0")</c>, baseline.json: <c>["net9.0"]</c>), in baseline.json's
        /// order; the others may allocate. A list that names every framework is written <c>true</c> instead.
        /// </summary>
        public static ZeroAllocation On(params string[] frameworks)
        {
            if (frameworks == null || frameworks.Length == 0)
            {
                throw new ArgumentException("name at least one framework; a scenario with no mark is false", nameof(frameworks));
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var framework in frameworks)
            {
                if (string.IsNullOrWhiteSpace(framework) || !seen.Add(framework))
                {
                    throw new ArgumentException("name each framework once (net8.0, net9.0)", nameof(frameworks));
                }
            }

            return new ZeroAllocation(false, (string[])frameworks.Clone());
        }

        /// <summary><c>true</c> is <see cref="All"/>, <c>false</c> is <see cref="None"/>.</summary>
        public static implicit operator ZeroAllocation(bool everywhere)
        {
            return FromBoolean(everywhere);
        }

        /// <summary><c>true</c> is <see cref="All"/>, <c>false</c> is <see cref="None"/>.</summary>
        public static ZeroAllocation FromBoolean(bool everywhere)
        {
            return everywhere ? All : None;
        }

        /// <summary>The mark holds on every framework.</summary>
        public bool Everywhere { get; }

        /// <summary>The frameworks of a mark that holds on some of them only; empty for <c>true</c> and <c>false</c>.</summary>
        public IReadOnlyList<string> Frameworks => _frameworks ?? Array.Empty<string>();

        /// <summary>Writes the mark as baseline.json spells it: <c>true</c>, <c>false</c> or the list of frameworks.</summary>
        public JsonWriter WriteTo(JsonWriter writer, string name)
        {
            if (_frameworks == null) return writer.Value(name, Everywhere);
            writer.BeginArray(name);
            foreach (var framework in _frameworks) writer.Value(null, framework);
            return writer.EndArray();
        }

        /// <summary>For the host's <c>list</c>: "zero", "-" or "zero on net9.0".</summary>
        public override string ToString()
        {
            if (_frameworks == null) return Everywhere ? "zero" : "-";
            return "zero on " + string.Join(", ", _frameworks);
        }
    }
}
