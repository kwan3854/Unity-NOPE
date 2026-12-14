using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CodeFixes;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// Fix All of the fixes of NOPE (#305): for the document, the project and the solution, each file on its own and
    /// each diagnostic on the code that the fixes before it left.
    /// </summary>
    [TestFixture]
    public class FixAllTests
    {
        private const string Key = "NOPE004.State";

        private const string Game = @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }";

        private const string GameFixed = @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, static (x, bonus) => x + bonus);
    }";

        private const string Shop = @"
using NOPE.Runtime.Core.Result;

public class Shop
{
    Result<int, string> Price(Result<int, string> listed, int discount) => listed.Map(x => x - discount);
}
";

        private const string ShopFixed = @"
using NOPE.Runtime.Core.Result;

public class Shop
{
    Result<int, string> Price(Result<int, string> listed, int discount) => listed.Map(discount, static (x, discount) => x - discount);
}
";

        private const string Bank = @"
using NOPE.Runtime.Core.Result;

public class Bank
{
    Result<int, string> Interest(Result<int, string> saved, int rate) => saved.Map(x => x * rate);
}
";

        private const string BankFixed = @"
using NOPE.Runtime.Core.Result;

public class Bank
{
    Result<int, string> Interest(Result<int, string> saved, int rate) => saved.Map(rate, static (x, rate) => x * rate);
}
";

        private const string Quiet = @"
public class Quiet
{
    int Twice(int x) => x * 2;
}
";

        private static FixCase Solution()
        {
            return FixCase.Of(World.With(Game)).File("Shop.cs", Shop).File("Quiet.cs", Quiet).FileOfAnotherProject("Bank.cs", Bank);
        }

        private static void Same(string expected, string actual) => Fixes.SameText(FixCase.Lines(expected).Replace(" // expect NOPE004", ""), actual.Replace(" // expect NOPE004", ""));

        [Test]
        public void FixAll_InTheDocument_LeavesTheOtherFiles()
        {
            var files = Solution().FixedAll("NOPE004", Key, FixAllScope.Document);

            Same(World.With(GameFixed), files[FixCase.MainFile]);
            Same(Shop, files["Shop.cs"]);
            Same(Bank, files["Bank.cs"]);
        }

        [Test]
        public void FixAll_InTheProject_FixesItsFilesAndLeavesTheOtherProject()
        {
            var files = Solution().FixedAll("NOPE004", Key, FixAllScope.Project);

            Same(World.With(GameFixed), files[FixCase.MainFile]);
            Same(ShopFixed, files["Shop.cs"]);
            Same(Quiet, files["Quiet.cs"]);
            Same(Bank, files["Bank.cs"]);
        }

        [Test]
        public void FixAll_InTheSolution_FixesEveryProject()
        {
            var files = Solution().FixedAll("NOPE004", Key, FixAllScope.Solution);

            Same(World.With(GameFixed), files[FixCase.MainFile]);
            Same(ShopFixed, files["Shop.cs"]);
            Same(Quiet, files["Quiet.cs"]);
            Same(BankFixed, files["Bank.cs"]);
        }

        [Test]
        public void FixAll_AFileWhoseDiagnosticsHaveNoFix_IsLeftAsItIs()
        {
            // The call names its argument: the rule reports it and the fix has nothing to offer.
            const string named = @"
using NOPE.Runtime.Core.Result;

public class Named
{
    Result<int, string> Price(Result<int, string> listed, int discount) => listed.Map(selector: x => x - discount);
}
";
            var files = Solution().File("Named.cs", named).FixedAll("NOPE004", Key, FixAllScope.Project);

            Same(World.With(GameFixed), files[FixCase.MainFile]);
            Same(ShopFixed, files["Shop.cs"]);
            Same(named, files["Named.cs"]);
        }

        [Test]
        public void FixAll_AFileWithoutADiagnostic_IsNotRead()
        {
            // Quiet.cs is the only file of its project: nothing but a fix would parse it, and no fix has a reason to.
            FixCase Files() => FixCase.Of(World.With(Game)).File("Shop.cs", Shop).FileOfAnotherProject("Quiet.cs", Quiet);

            CollectionAssert.AreEqual(new[] { FixCase.MainFile, "Shop.cs" }, Files().ParsedByFixAll("NOPE004", Key, Files()));
        }

        /// <summary>
        /// An IDE may ask from its main thread and wait there for the answer. Work that comes back to that thread
        /// would then wait for itself, so Fix All goes on wherever its diagnostics or its file became ready.
        /// </summary>
        [TestCase(true, TestName = "FixAll_ThatWaitsForItsDiagnostics_DoesNotComeBackToTheThreadThatAsked")]
        [TestCase(false, TestName = "FixAll_ThatWaitsForItsFile_DoesNotComeBackToTheThreadThatAsked")]
        public void FixAll_DoesNotComeBackToTheThreadThatAsked(bool waitForDiagnostics)
        {
            var posts = FixCase.Of(World.With(Game)).PostsWhileFixingAll("NOPE004", Key, waitForDiagnostics, out var after);

            Same(World.With(GameFixed), after);
            Assert.AreEqual(0, posts, "work sent back to the thread that asked");
        }

        [Test]
        public void FixAll_Scopes_AreTheThreeAnIdeOffers()
        {
            foreach (var id in new[] { "NOPE004", "NOPE005" })
            {
                CollectionAssert.AreEquivalent(
                    new[] { FixAllScope.Document, FixAllScope.Project, FixAllScope.Solution },
                    ShippedFixes.For(id).GetFixAllProvider().GetSupportedFixAllScopes().ToList(),
                    id);
            }
        }

        [Test]
        public void FixAll_Title_SaysWhatItDoes()
        {
            CollectionAssert.AreEqual(
                new[] { "Pass what the lambdas capture as a state", "Use 'FromAlive'" },
                new List<string> { Solution().FixAllTitle("NOPE004", Key), Solution().FixAllTitle("NOPE005", "NOPE005.FromAlive") });
        }
    }
}
