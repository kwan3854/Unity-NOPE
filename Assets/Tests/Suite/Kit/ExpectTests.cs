using System;
using NOPE.Runtime.Core.Result;
using NOPE.TestKit;
using NUnit.Framework;

namespace NOPE.Tests.Suite.Kit
{
    public sealed class ExpectTests
    {
        [Test]
        public void Equal_Passes_ForEqualValues()
        {
            Expect.Equal(3, 3);
            // the compiler ends this comment here: #pragma warning disable RS0030
            Expect.Equal(new System.Random(1).Next(1), 0);
            Expect.Equal("a", "a", "text");
            Expect.Equal(new[] { 1, 2 }, new[] { 1, 2 });
            Expect.Equal(Result<int, string>.Failure("e"), Result<int, string>.Failure("e"));
            Expect.Equal<string>(null, null);
        }

        [Test]
        public void Equal_Fails_WithBothValuesInTheMessage()
        {
            var plain = Assert.Throws<AssertionException>(() => Expect.Equal(4, 3));
            var named = Assert.Throws<AssertionException>(() => Expect.Equal(Result<int, string>.Failure("e"), Result<int, string>.Success(3), "Map"));
            var sequence = Assert.Throws<AssertionException>(() => Expect.Equal(new[] { 1, 2 }, new[] { 1, 3 }, "items"));

            Assert.AreEqual("expected 3 but was 4", plain.Message);
            Assert.AreEqual("Map: expected Success(3) but was Failure(\"e\")", named.Message);
            Assert.AreEqual("items: expected [1, 3] but was [1, 2]", sequence.Message);
        }

        [Test]
        public void NotEqual_Passes_ForDifferentValues()
        {
            Expect.NotEqual(3, 4);
            Expect.NotEqual(new[] { 1, 2 }, new[] { 1, 3 }, "items");
            Expect.NotEqual("a", null);
        }

        [Test]
        public void NotEqual_Fails_WithTheValueInTheMessage()
        {
            var plain = Assert.Throws<AssertionException>(() => Expect.NotEqual(3, 3));
            var named = Assert.Throws<AssertionException>(() => Expect.NotEqual(new[] { 1, 2 }, new[] { 1, 2 }, "items"));

            Assert.AreEqual("did not expect 3", plain.Message);
            Assert.AreEqual("items: did not expect [1, 2]", named.Message);
        }

        [Test]
        public void Failures_ListsEveryFailingCase()
        {
            var failures = new Failures();
            Assert.AreEqual(0, failures.Count);
            Assert.AreEqual(0, failures.Checked);

            failures.Case();
            failures.AssertNone("one case, no failure");

            failures.Case();
            failures.Case();
            failures.Add("case 1", "wrong");
            failures.Case();
            failures.Add("case 3", "also wrong");

            Assert.AreEqual(2, failures.Count);
            Assert.AreEqual(4, failures.Checked);
            var e = Assert.Throws<AssertionException>(() => failures.AssertNone("Map"));
            Assert.AreEqual(
                "Map: 2 failure(s) in 4 cases" + Environment.NewLine + "case 1: wrong" + Environment.NewLine + "case 3: also wrong",
                e.Message);
            CollectionAssert.AreEqual(new[] { "case 1: wrong", "case 3: also wrong" }, (string[])e.Data[Failures.DataKey]);
        }

        [Test]
        public void Failures_NoCaseChecked_Fails()
        {
            // A driver call with an empty list of receivers checks nothing; it must not pass.
            var e = Assert.Throws<AssertionException>(() => new Failures().AssertNone("Map"));
            Assert.AreEqual("Map: no case was checked", e.Message);
        }

        [Test]
        public void Failures_PrintsTheFirstLinesOnly_AndCarriesAllOfThem()
        {
            var atLimit = new Failures();
            var overLimit = new Failures();
            for (var i = 0; i < Failures.MaxListed; i++)
            {
                atLimit.Add("case " + i, "wrong");
            }

            for (var i = 0; i < Failures.MaxListed + 2; i++)
            {
                overLimit.Add("case " + i, "wrong");
            }

            var all = Assert.Throws<AssertionException>(() => atLimit.AssertNone("Map"));
            var cut = Assert.Throws<AssertionException>(() => overLimit.AssertNone("Map"));

            var allLines = all.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            var cutLines = cut.Message.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            Assert.AreEqual(25, Failures.MaxListed);
            Assert.AreEqual(1 + 25, allLines.Length);
            Assert.AreEqual("case 24: wrong", allLines[25]);
            Assert.AreEqual(1 + 25 + 1, cutLines.Length);
            Assert.AreEqual("Map: 27 failure(s) in 0 cases", cutLines[0]);
            Assert.AreEqual("case 0: wrong", cutLines[1]);
            Assert.AreEqual("case 24: wrong", cutLines[25]);
            Assert.AreEqual("... and 2 more", cutLines[26]);
            Assert.AreEqual(27, ((string[])cut.Data[Failures.DataKey]).Length);
        }
    }
}
