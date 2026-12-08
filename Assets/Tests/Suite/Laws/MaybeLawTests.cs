using NOPE.Runtime.Core.Maybe;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    public sealed class MaybeLawTests
    {
        private static readonly Gen<Maybe<int>> AnyMaybe = Gens.Maybe(Gens.Int);

        [Test]
        public void Functor_Identity()
        {
            Property.ForAll(AnyMaybe, m => Expect.Equal(m.Map(x => x), m));
        }

        [Test]
        public void Functor_Composition_ForFunctionsThatDoNotReturnNull()
        {
            Property.ForAll(AnyMaybe, Gens.IntFunc, Gens.IntFunc, (m, f, g) =>
                Expect.Equal(m.Map(f.Invoke).Map(g.Invoke), m.Map(x => g.Invoke(f.Invoke(x)))));
        }

        [Test]
        public void Functor_Composition_DoesNotHold_WhenTheFirstFunctionReturnsNull()
        {
            // Documented deviation (behavior contract, "Maybe<T>.Map"): Map goes through Maybe.From,
            // so a selector that returns null produces None and the rest of the chain is skipped.
            var m = Maybe<int>.From(1);
            var stepwise = m.Map(x => (string)null).Map(s => s == null ? "was null" : s);
            var composed = m.Map(x => ((string)null) == null ? "was null" : "unreachable");

            Expect.Equal(stepwise, Maybe<string>.None);
            Expect.Equal(composed, Maybe<string>.From("was null"));
        }

        [Test]
        public void Equality_AndHashCode()
        {
            Property.ForAll(AnyMaybe, AnyMaybe, (a, b) =>
            {
                Assert.That(a.Equals(a), Is.True, "reflexive");
                var equal = a.Equals(b);
                Assert.That(b.Equals(a), Is.EqualTo(equal), "symmetric");
                Assert.That(a == b, Is.EqualTo(equal), "operator ==");
                Assert.That(a != b, Is.EqualTo(!equal), "operator !=");
                Assert.That(a.Equals((object)b), Is.EqualTo(equal), "Equals(object)");
                if (equal) Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()), "equal values, equal hash codes");
                Assert.That(a.GetHashCode(), Is.EqualTo(a.HasValue ? a.Value.GetHashCode() : 0), "hash is the value's hash, 0 for None");
            });
        }
    }
}
