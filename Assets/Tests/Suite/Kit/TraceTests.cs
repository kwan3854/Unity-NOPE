using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class TraceTests
    {
        private static Trace Of(params object[] arguments)
        {
            var trace = new Trace();
            foreach (var argument in arguments)
            {
                trace.Add("f", argument);
            }

            return trace;
        }

        [Test]
        public void Count_AndCountOf_CountTheInvocations()
        {
            var trace = new Trace();
            Assert.AreEqual(0, trace.Count);
            Assert.AreEqual(0, trace.CountOf("f"));

            trace.Add("f", 1);
            trace.Add("g");
            trace.Add("f", 2);

            Assert.AreEqual(3, trace.Count);
            Assert.AreEqual(2, trace.CountOf("f"));
            Assert.AreEqual(1, trace.CountOf("g"));
            Assert.AreEqual(0, trace.CountOf("h"));
        }

        [Test]
        public void ToString_ListsNamesAndArguments()
        {
            var trace = new Trace();
            Assert.AreEqual("[]", trace.ToString());

            trace.Add("selector", 41);
            Assert.AreEqual("[selector(41)]", trace.ToString());

            trace.Add("action");
            trace.Add("f", (1, "a"));
            trace.Add("g", null);
            Assert.AreEqual("[selector(41), action(), f((1, \"a\")), g(null)]", trace.ToString());
        }

        [Test]
        public void Equals_NeedsTheSameInvocationsInTheSameOrder()
        {
            Assert.IsTrue(new Trace().Equals(new Trace()));
            Assert.IsTrue(Of(1, 2).Equals(Of(1, 2)));
            Assert.IsFalse(Of(1, 2).Equals(Of(2, 1)), "order");
            Assert.IsFalse(Of(1, 2).Equals(Of(1)), "fewer");
            Assert.IsFalse(Of(1).Equals(Of(1, 2)), "more");
            Assert.IsFalse(Of(1, 2).Equals(Of(1, 3)), "argument");
            Assert.IsTrue(Of(new[] { 1, 2 }).Equals(Of(new[] { 1, 2 })), "arguments are compared like values");
            Assert.IsFalse(Of(1).Equals(null));
        }

        [Test]
        public void Equals_ComparesTheNames()
        {
            var f = new Trace();
            var g = new Trace();
            f.Add("f", 1);
            g.Add("g", 1);

            Assert.IsFalse(f.Equals(g));
        }

        [Test]
        public void Equals_TellsNoArgumentFromANullArgument()
        {
            var none = new Trace();
            var withNull = new Trace();
            none.Add("f");
            withNull.Add("f", null);

            Assert.IsFalse(none.Equals(withNull));
            Assert.AreEqual("[f()]", none.ToString());
            Assert.AreEqual("[f(null)]", withNull.ToString());
        }

        [Test]
        public void ObjectEquals_AndGetHashCode_AgreeWithEquals()
        {
            object same = Of(1, 2);

            Assert.IsTrue(Of(1, 2).Equals(same));
            Assert.IsFalse(Of(1, 2).Equals((object)"[f(1), f(2)]"));
            Assert.AreEqual(Of(1, 2).GetHashCode(), Of(1, 2).GetHashCode());
            Assert.AreNotEqual(Of(1, 2).GetHashCode(), Of(1).GetHashCode());
        }
    }
}
