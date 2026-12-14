using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// The check that every fix of NOPE goes through before it is offered (#305): the file gets text, so the text,
    /// read again by the parser, has to be the code that the fix built.
    ///
    /// The shipped fixes build no tree whose text is other code and still compiles: where one would (a type that has
    /// no name to write), the compiler refuses the text as well. So these tests hand the check such a tree. Without
    /// the check, a later mistake in a fix would reach a file as code that compiles and means something else.
    /// </summary>
    [TestFixture]
    public class FixCheckTests
    {
        private const string Members = @"
    int Rest(int total, int spent, int kept)
    {
        return total - spent;
    }";

        private static SyntaxNode Spent(SyntaxNode root)
        {
            return root.DescendantNodes().OfType<BinaryExpressionSyntax>().Single(binary => binary.ToString() == "total - spent").Right;
        }

        [Test]
        public void Check_ATreeWhoseTextIsOtherCode_IsRefused_ThoughTheTextCompiles()
        {
            // 'total - (spent + kept)' built without the parentheses is the text 'total - spent + kept': that
            // compiles, and it is (total - spent) + kept.
            var fix = FixCase.Of(World.With(Members));

            Assert.Multiple(() =>
            {
                Assert.IsFalse(fix.PassesTheCheck(Spent, SyntaxFactory.ParseExpression("spent + kept")), "the text reads as (total - spent) + kept");
                Assert.IsTrue(fix.PassesTheCheck(Spent, SyntaxFactory.ParseExpression("(spent + kept)")), "the same code with its parentheses is what the fix built");
            });
        }

        [Test]
        public void Check_ATreeWhoseTextDoesNotCompile_IsRefused()
        {
            var fix = FixCase.Of(World.With(Members));

            Assert.IsFalse(fix.PassesTheCheck(Spent, SyntaxFactory.ParseExpression("missing")), "'missing' is no name in the method");
        }
    }
}
