using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Laws
{
    /// <summary>
    /// Monad laws of Bind (test-architecture.md, section 6): Success / From is a left and a right identity, and Bind is
    /// associative. SelectMany, the LINQ form, is Bind followed by Map.
    /// </summary>
    public sealed class MonadLawTests
    {
        [Test]
        public void Monad_ResultBind_LeftIdentity()
        {
            Property.Check(Gens.Int, Gens.IntBinder, (a, f) =>
                Expect.Equal(Result<int, string>.Success(a).Bind(f.Invoke), f.Invoke(a)))
                .AssertInputs(0xA1BA3547B74EC33DUL);
        }

        [Test]
        public void Monad_ResultBind_RightIdentity()
        {
            Property.Check(LawInputs.ResultIntStr, r =>
                Expect.Equal(r.Bind(x => Result<int, string>.Success(x)), r))
                .AssertInputs(0x3ED7A1F4C5BADAD7UL);
        }

        [Test]
        public void Monad_ResultBind_Associativity()
        {
            Property.Check(LawInputs.ResultIntStr, Gens.IntBinder, Gens.IntBinder, (r, f, g) =>
                Expect.Equal(r.Bind(f.Invoke).Bind(g.Invoke), r.Bind(x => f.Invoke(x).Bind(g.Invoke))))
                .AssertInputs(0x16B36FFF6C0AFE7FUL);
        }

        [Test]
        public void Monad_MaybeBind_LeftIdentity()
        {
            Property.Check(Gens.Int, Gens.IntMaybeBinder, (a, f) =>
                Expect.Equal(Maybe<int>.From(a).Bind(f.Invoke), f.Invoke(a)))
                .AssertInputs(0xE70D13A06467531AUL);
        }

        [Test]
        public void Monad_MaybeBind_RightIdentity()
        {
            Property.Check(LawInputs.MaybeInt, m =>
                Expect.Equal(m.Bind(x => Maybe<int>.From(x)), m))
                .AssertInputs(0xBFE59D058EA2C352UL);
        }

        [Test]
        public void Monad_MaybeBind_Associativity()
        {
            Property.Check(LawInputs.MaybeInt, Gens.IntMaybeBinder, Gens.IntMaybeBinder, (m, f, g) =>
                Expect.Equal(m.Bind(f.Invoke).Bind(g.Invoke), m.Bind(x => f.Invoke(x).Bind(g.Invoke))))
                .AssertInputs(0x76BFC6BE4F4D35ADUL);
        }

        /// <summary>SelectMany(b, s) == Bind(x => b(x).Map(y => s(x, y))).</summary>
        [Test]
        public void Monad_MaybeSelectMany_IsBindThenMap()
        {
            Property.Check(LawInputs.MaybeInt, Gens.IntMaybeBinder, Gens.IntFunc2, (m, b, s) =>
                Expect.Equal(m.SelectMany(b.Invoke, s.Invoke), m.Bind(x => b.Invoke(x).Map(y => s.Invoke(x, y)))))
                .AssertInputs(0x27DF44411C3366FEUL);
        }
    }
}
