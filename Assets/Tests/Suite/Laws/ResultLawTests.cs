using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Algebraic laws of Result&lt;T, E&gt;, checked over generated inputs (seeded, 200 cases each).
    /// These hold for any correct implementation, so they survive every performance refactor.
    /// </summary>
    public sealed class ResultLawTests
    {
        private static readonly Gen<Result<int, string>> AnyResult = Gens.Result(Gens.Int, Gens.Str);

        private static Result<int, string> Success(int value) => Result<int, string>.Success(value);

        // ---- Functor ----------------------------------------------------------------------

        [Test]
        public void Functor_Identity()
        {
            Property.ForAll(AnyResult, r => Expect.Equal(r.Map(x => x), r));
        }

        [Test]
        public void Functor_Composition()
        {
            Property.ForAll(AnyResult, Gens.IntFunc, Gens.IntFunc, (r, f, g) =>
                Expect.Equal(r.Map(f.Invoke).Map(g.Invoke), r.Map(x => g.Invoke(f.Invoke(x)))));
        }

        // ---- Monad ------------------------------------------------------------------------

        [Test]
        public void Monad_LeftIdentity()
        {
            Property.ForAll(Gens.Int, Gens.IntBinder, (a, f) =>
                Expect.Equal(Success(a).Bind(f.Invoke), f.Invoke(a)));
        }

        [Test]
        public void Monad_RightIdentity()
        {
            Property.ForAll(AnyResult, r => Expect.Equal(r.Bind(Success), r));
        }

        [Test]
        public void Monad_Associativity()
        {
            Property.ForAll(AnyResult, Gens.IntBinder, Gens.IntBinder, (r, f, g) =>
                Expect.Equal(r.Bind(f.Invoke).Bind(g.Invoke), r.Bind(x => f.Invoke(x).Bind(g.Invoke))));
        }

        [Test]
        public void Map_IsBindWithSuccess()
        {
            Property.ForAll(AnyResult, Gens.IntFunc, (r, f) =>
                Expect.Equal(r.Map(f.Invoke), r.Bind(x => Success(f.Invoke(x)))));
        }

        // ---- Equality and hashing ---------------------------------------------------------

        [Test]
        public void Equality_IsReflexiveSymmetricAndConsistentAcrossAllEntryPoints()
        {
            Property.ForAll(AnyResult, AnyResult, (a, b) =>
            {
                Assert.That(a.Equals(a), Is.True, "reflexive");
                var equal = a.Equals(b);
                Assert.That(b.Equals(a), Is.EqualTo(equal), "symmetric");
                Assert.That(a == b, Is.EqualTo(equal), "operator ==");
                Assert.That(a != b, Is.EqualTo(!equal), "operator !=");
                Assert.That(a.Equals((object)b), Is.EqualTo(equal), "Equals(object)");
                if (equal) Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()), "equal values, equal hash codes");
            });
        }

        [Test]
        public void Equality_IsStructural()
        {
            Property.ForAll(Gens.Int, Gens.Str, (v, e) =>
            {
                Expect.Equal(Success(v), Success(v));
                Expect.Equal(Result<int, string>.Failure(e), Result<int, string>.Failure(e));
                Expect.NotEqual(Success(v), Success(unchecked(v + 1)));
                Expect.NotEqual(Result<int, string>.Failure(e), Result<int, string>.Failure(e + "!"));
            });
        }

        [Test]
        public void Equality_SuccessNeverEqualsFailure_EvenWithEqualPayloads()
        {
            Property.ForAll(Gens.Int, v =>
                Expect.NotEqual(Result<int, int>.Success(v), Result<int, int>.Failure(v)));
        }

        [Test]
        public void HashCode_IsThePayloadHashCode()
        {
            // 1.4.1 baseline (behavior contract, "Result<T, E>"): the hash of a result is the hash of its payload.
            Property.ForAll(Gens.Int, Gens.Str, (v, e) =>
            {
                Assert.That(Success(v).GetHashCode(), Is.EqualTo(v.GetHashCode()));
                Assert.That(Result<int, string>.Failure(e).GetHashCode(), Is.EqualTo(e.GetHashCode()));
            });
            Assert.That(Result<string, string>.Success(null).GetHashCode(), Is.EqualTo(0));
            Assert.That(Result<string, string>.Failure(null).GetHashCode(), Is.EqualTo(0));
        }

        [Test]
        public void Default_IsAFailureWithDefaultError()
        {
            var d = default(Result<int, string>);
            Assert.That(d.IsFailure, Is.True);
            Assert.That(d.Error, Is.Null);
            Expect.Equal(d, Result<int, string>.Failure(null));
        }
    }
}
